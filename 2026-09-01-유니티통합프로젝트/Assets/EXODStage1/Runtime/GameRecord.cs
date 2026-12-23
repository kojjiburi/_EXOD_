using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 플레이 기록을 구글 시트(컴파일러 게임 점수 시트의 "EXOD" 탭)에 보냅니다. (사용자 요청 2026-12-18)
/// - 순서: 시작하기 → 난이도(이지/하드) → 닉네임·학번이름 → 보이지 않는 타이머 시작 (StartScreen)
///   [다시 시작]은 난이도만 다시 고르고 같은 닉네임으로 타이머를 새로 시작 (PlayerFaintController.Restart)
///   학번이름은 시트 기록 칸에만 저장. 다음에 켜도 마지막 닉네임·학번이름이 미리 채워짐.
/// - 모든 엔딩(간호·순응·청혼·탈출)에서 한 판에 한 번 보냄 (PlayerFaintController.ShowEndScreen)
///
/// 점수 공식 (팀원 공식 그림 2026-12-18)
///   기본 30000
///   − 타이머 1초마다 100   (닉네임 입력을 마친 순간부터, 화면에 안 보임)
///   − 일차가 1일 지날 때마다 1000   (DAY 1에 끝나면 0)
///   − 하트 1개 잃을 때마다 500
///   − 방(침실)에 있을 때 여자친구가 찾아오면 200   (DangerLevel: VisitSafe / VisitRoomCheck / VisitBedtime)
///   + 기믹을 풀 때마다 500 × (11 − 진행 일차) + 1000   (10일을 넘기면 앞부분은 계산 안 하고 1000만, DangerLevel.GimmickSolved)
///   + 운명의 갈림길을 보지 않고 탈출·청혼 엔딩 10000
///   − 배드 엔딩(간호·순응) 10000
///
/// 보내는 곳: 컴파일러 게임 점수 시트의 공용 기록 주소 ("먼저 읽기" 탭 3번). EXOD 탭 11행부터 한 줄씩 적힘.
///   HTTP POST, JSON {"game":"exod","key":열쇠,"name":별명,"values":["진엔딩" 등 엔딩 표시명, 난이도("하드"/"이지"), 점수],"id":판마다 새 글자}
///   EXOD 탭 순위 기준(노란 칸, 2026-12-23 변경): 1순위 엔딩(글자, 좋은 순서 "진엔딩, 타임오버 · 진엔딩, 배드엔딩") / 2순위 난이도(글자, 좋은 순서 "하드, 이지") / 3순위 점수(클수록 위). 걸린 시간은 안 보냄(엔딩 화면에만 표시).
///   엔딩(EndingLabel): 진엔딩(탈출·청혼, 운명의 갈림길 안 봄) / 타임오버 · 진엔딩(갈림길을 보고 탈출·청혼) / 배드엔딩(순응·간호)
///   (사용자 요청 2026-12-23, 전엔 3순위가 일차였음). 글자로 보내고, 시트 C9에 적힌 순서대로 순위가 매겨짐
///   학번이름은 이 형식에 칸이 없어 보내지 않음 (기기에만 저장).
/// ⚠ 열쇠(EXOD 탭 E2)는 공개 GitHub에 올리면 안 되므로 코드에 없음:
///   Assets/Resources/EXODStage1/RecordKey.txt 에 열쇠 한 줄만 적어 둠 (.git/info/exclude로 커밋 제외). 파일이 없으면 보내지 않음.
/// </summary>
public static class GameRecord
{
    public const string WebAppUrl = "https://script.google.com/macros/s/AKfycbyHOnSmEOBY4BUuyugKtdvLI19Co55ApREi9BpAb7cZHH-J87K-9aqthx71HnRTI7Uf/exec";
    public const string GameId = "exod";   // EXOD 탭 B2
    private const string KeyResource = "EXODStage1/RecordKey";   // 열쇠 파일 (커밋 안 함)
    public const string SheetName = "EXOD";
    public const int NicknameMaxLength = 20;    // 2026-12-19 사용자 요청으로 10 → 20
    public const int StudentIdMaxLength = 24;   // 예: 10716홍길동 (12 → 24)

    // 점수 공식 값
    public const int BaseScore = 30000;
    public const int PenaltyPerSecond = 100;
    public const int PenaltyPerDay = 1000;
    public const int PenaltyPerHeart = 500;
    public const int PenaltyPerRoomVisit = 200;
    public const int GimmickDayFactor = 500;     // × (11 − 진행 일차)
    public const int GimmickDayLimit = 10;       // 이 일차를 넘기면 위 계산 안 함
    public const int GimmickBonus = 1000;
    public const int GoodEndingBonus = 10000;    // 운명의 갈림길 없이 탈출·청혼
    public const int BadEndingPenalty = 10000;   // 간호·순응
    public const int HardModeBonus = 30000;      // 하드 모드 (2026-12-19: 이지·하드 순위표를 하나로 합치면서 추가)

    private const string NicknameKey = "EXOD.Nickname";
    private const string StudentIdKey = "EXOD.StudentId";

    private static float runStartTime = -1f;
    private static bool submitted;
    private static int heartsLost;
    private static int roomVisits;
    private static int gimmickPoints;
    private static int gimmicksSolved;
    private static bool fateSeen;

    public static bool IsRunning => runStartTime >= 0f && !submitted;

    /// <summary>닉네임 (마지막에 쓴 값을 기억)</summary>
    public static string Nickname
    {
        get => PlayerPrefs.GetString(NicknameKey, string.Empty);
        set
        {
            PlayerPrefs.SetString(NicknameKey, Clean(value));
            PlayerPrefs.Save();
        }
    }

    /// <summary>학번이름 (예: 10716홍길동)</summary>
    public static string StudentId
    {
        get => PlayerPrefs.GetString(StudentIdKey, string.Empty);
        set
        {
            PlayerPrefs.SetString(StudentIdKey, Clean(value, StudentIdMaxLength));
            PlayerPrefs.Save();
        }
    }

    /// <summary>기록을 보냈는지 / 보내는 중 / 실패 안내</summary>
    public static string LastStatus { get; private set; } = string.Empty;

    public static string Clean(string value) => Clean(value, NicknameMaxLength);

    public static string Clean(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        value = value.Trim().Replace("\n", " ").Replace("\r", " ").Replace("\t", " ");
        // 시트에서 수식으로 읽히지 않게
        while (value.Length > 0 && (value[0] == '=' || value[0] == '+' || value[0] == '-' || value[0] == '@'))
            value = value.Substring(1);
        return value.Length > maxLength ? value.Substring(0, maxLength) : value;
    }

    // ─── 이번 판 기록 ───

    /// <summary>닉네임 입력을 마친 순간 (처음 시작) / 난이도를 다시 고른 순간 ([다시 시작])</summary>
    public static void StartRun()
    {
        runStartTime = Time.realtimeSinceStartup;
        submitted = false;
        heartsLost = 0;
        roomVisits = 0;
        gimmickPoints = 0;
        gimmicksSolved = 0;
        fateSeen = false;
        LastStatus = string.Empty;
        HasLastRecord = false;
        Runner.Instance.ResetHeartWatch();
    }

    public static int ElapsedSeconds => runStartTime < 0f ? 0 : Mathf.FloorToInt(Time.realtimeSinceStartup - runStartTime);

    /// <summary>걸린 일수 (지금 일차)</summary>
    public static int Days => GManager.Instance != null ? Mathf.Max(1, GManager.Instance.Day) : 1;

    /// <summary>방(침실)에 있을 때 여자친구가 찾아옴 (DangerLevel)</summary>
    public static void OnRoomVisit()
    {
        if (IsRunning)
            roomVisits++;
    }

    /// <summary>기믹을 풀었을 때 (DangerLevel.GimmickSolved)</summary>
    public static void OnGimmickSolved()
    {
        if (!IsRunning)
            return;
        int day = Days;
        gimmickPoints += (day <= GimmickDayLimit ? GimmickDayFactor * (11 - day) : 0) + GimmickBonus;
        gimmicksSolved++;
    }

    /// <summary>운명의 갈림길을 봤을 때 (PlayerFaintController.FateRoutine)</summary>
    public static void OnFateSeen()
    {
        if (IsRunning)
            fateSeen = true;
    }

    private static void OnHeartLost(int amount)
    {
        if (IsRunning)
            heartsLost += amount;
    }

    public static int Score(EndingStyle ending)
    {
        bool good = ending == EndingStyle.Escape || ending == EndingStyle.Proposal;
        bool bad = ending == EndingStyle.GameOver || ending == EndingStyle.Submission;

        int score = BaseScore;
        score -= PenaltyPerSecond * ElapsedSeconds;
        score -= PenaltyPerDay * (Days - 1);
        score -= PenaltyPerHeart * heartsLost;
        score -= PenaltyPerRoomVisit * roomVisits;
        score += gimmickPoints;
        if (good && !fateSeen)
            score += GoodEndingBonus;
        if (bad)
            score -= BadEndingPenalty;
        if (!GameDifficulty.IsEasy)
            score += HardModeBonus;
        return score;
    }

    /// <summary>엔딩 화면이 뜰 때 한 번 기록을 보냄</summary>
    /// <summary>마지막으로 낸 점수 (청혼 엔딩 베일에 표시, PlayerFaintController)</summary>
    public static int LastScore { get; private set; }

    // ─── 엔딩 화면 기록 칸 (부스 운영 모드, 사용자 요청 2026-12-23) ───
    /// <summary>이번 판 기록을 엔딩 화면에 보여 줄 수 있는지 (부스 운영 모드에서 낸 판)</summary>
    public static bool HasLastRecord { get; private set; }
    public static string LastNickname { get; private set; } = string.Empty;
    public static string LastEndingLabel { get; private set; } = string.Empty;
    public static string LastDifficultyLabel { get; private set; } = string.Empty;
    public static int LastElapsedSeconds { get; private set; }
    /// <summary>지금 순위 (1부터). 0 = 확인 중, -1 = 확인 못 함</summary>
    public static int LastRank { get; private set; }
    public static int LastRankTotal { get; private set; }
    /// <summary>순위를 받아 왔거나 못 받았을 때 (EndingScreen이 기록 칸을 다시 씀)</summary>
    public static event System.Action LastRecordChanged;

    /// <summary>시트 2순위 난이도: "하드" / "이지" 글자로 보냄 (시트 D9 "하드, 이지" 순서, 사용자 요청 2026-12-23)</summary>
    public static string DifficultyValue => GameDifficulty.Label;

    public static void Submit(EndingStyle ending)
    {
        if (!IsRunning)
        {
            if (!submitted)
                LastScore = Score(ending);   // 기록 없이 시작한 판(테스트 등)도 화면에는 점수
            return;
        }
        Runner.Instance.CheckHearts();   // 마지막 하트 변화까지 반영

        string nickname = Nickname;
        if (string.IsNullOrEmpty(nickname))
            nickname = "익명";
        int days = Days;
        int score = Score(ending);
        LastScore = score;
        if (!BoothMode.IsOn)
        {
            submitted = true;   // 부스 운영 모드가 아니면 닉네임을 안 받으므로 순위표에 안 보냄 (2026-12-19)
            return;
        }
        HasLastRecord = true;
        LastNickname = nickname;
        LastEndingLabel = EndingLabel(ending);
        LastDifficultyLabel = GameDifficulty.Label;
        LastElapsedSeconds = ElapsedSeconds;
        LastRank = 0;
        LastRankTotal = 0;
        string summary = $"{nickname} / {GameDifficulty.Label} / {EndingName(ending)}({EndingLabel(ending)}) / {days}일 / {score}점 "
            + $"(시간 {ElapsedSeconds}초, 하트 -{heartsLost}, 방문 {roomVisits}, 기믹 {gimmicksSolved}개 +{gimmickPoints}, 갈림길 {(fateSeen ? "봄" : "안 봄")})";
        submitted = true;

        TextAsset keyFile = Resources.Load<TextAsset>(KeyResource);
        string key = keyFile != null ? keyFile.text.Trim() : string.Empty;
        if (string.IsNullOrEmpty(key))
        {
            LastStatus = "기록 열쇠가 없어 저장하지 않았습니다.";
            Debug.Log("[GameRecord] RecordKey.txt가 없어 보내지 않음: " + summary);
            SetRank(-1, 0);
            return;
        }
        Debug.Log("[GameRecord] 기록 보냄: " + summary);

        string json = "{\"game\":" + Json(GameId) + ",\"key\":" + Json(key) + ",\"name\":" + Json(nickname)
            + ",\"values\":[" + Json(EndingLabel(ending)) + "," + Json(DifficultyValue) + "," + score + "]"   // EXOD 탭 순위 기준: 엔딩(글자) / 난이도(글자) / 점수 (2026-12-23)
            + ",\"id\":" + Json(System.Guid.NewGuid().ToString("N")) + "}";
        Runner.Instance.StartCoroutine(Send(json, nickname));
    }

    private static void SetRank(int rank, int total)
    {
        LastRank = rank;
        LastRankTotal = total;
        LastRecordChanged?.Invoke();
    }

    /// <summary>
    /// 기록을 낸 뒤 순위표를 다시 받아 이 닉네임이 몇 등인지 찾습니다.
    /// 시트 공용 주소 ?game=exod 의 rows는 순위 순서 (같은 닉네임은 가장 좋은 기록 하나만).
    /// </summary>
    private static IEnumerator FetchRank(string nickname)
    {
        string wanted = Clean(nickname).ToLowerInvariant();
        using (UnityWebRequest request = UnityWebRequest.Get(WebAppUrl + "?game=" + GameId))
        {
            request.timeout = 10;
            yield return request.SendWebRequest();
            string answer = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            int rows = answer.IndexOf("\"rows\":", System.StringComparison.Ordinal);
            if (request.result != UnityWebRequest.Result.Success || !answer.Contains("\"ok\":true") || rows < 0)
            {
                Debug.LogWarning("[GameRecord] 순위 확인 실패: " + request.error);
                SetRank(-1, 0);
                yield break;
            }

            int rank = 0, index = 0;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                answer.Substring(rows), "\"name\":\"((?:[^\"\\\\]|\\\\.)*)\""))
            {
                index++;
                string name = System.Text.RegularExpressions.Regex.Unescape(m.Groups[1].Value);
                if (rank == 0 && Clean(name).ToLowerInvariant() == wanted)
                    rank = index;
            }
            SetRank(rank > 0 ? rank : -1, index);
        }
    }

    /// <summary>
    /// 시트 1순위 엔딩 표시명 (사용자 요청 2026-12-23). 시트 EXOD 탭 C9의 순서와 글자가 똑같아야 순위가 매겨짐.
    ///   진엔딩: 운명의 갈림길을 보지 않고 탈출·청혼
    ///   타임오버 · 진엔딩: 운명의 갈림길을 보고 탈출·청혼
    ///   배드엔딩: 순응·간호
    /// </summary>
    public static string EndingLabel(EndingStyle ending)
    {
        bool trueEnding = ending == EndingStyle.Escape || ending == EndingStyle.Proposal;
        if (!trueEnding)
            return "배드엔딩";
        return fateSeen ? "타임오버 · 진엔딩" : "진엔딩";
    }

    private static string Json(string value)
    {
        var sb = new System.Text.StringBuilder("\"");
        foreach (char c in value ?? string.Empty)
        {
            if (c == '"' || c == '\\') sb.Append('\\').Append(c);
            else if (c < ' ') sb.AppendFormat("\\u{0:x4}", (int)c);
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }

    private static string EndingName(EndingStyle ending)
    {
        switch (ending)
        {
            case EndingStyle.GameOver: return "간호 엔딩";
            case EndingStyle.Submission: return "순응 엔딩";
            case EndingStyle.Proposal: return "청혼 엔딩";
            case EndingStyle.Escape: return "탈출 엔딩";
            default: return ending.ToString();
        }
    }

    /// <summary>
    /// 시트에 같은 닉네임이 이미 있는지 확인합니다 (중복 닉네임 금지, 사용자 요청 2026-12-19).
    /// done(true) 있음 / done(false) 없음 / done(null) 확인 못 함(인터넷 끊김 등 → 막지 않음)
    /// 시트 공용 주소에 ?game=exod 로 물으면 지금 순위표의 이름 목록(rows[].name)을 돌려줌.
    /// </summary>
    public static IEnumerator CheckNicknameTaken(string nickname, System.Action<bool?> done)
    {
        string wanted = Clean(nickname).ToLowerInvariant();
        using (UnityWebRequest request = UnityWebRequest.Get(WebAppUrl + "?game=" + GameId))
        {
            request.timeout = 8;
            yield return request.SendWebRequest();
            string answer = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            if (request.result != UnityWebRequest.Result.Success || !answer.Contains("\"ok\":true"))
            {
                Debug.LogWarning("[GameRecord] 닉네임 중복 확인 실패: " + request.error);
                done(null);
                yield break;
            }

            int rows = answer.IndexOf("\"rows\":", System.StringComparison.Ordinal);
            if (rows < 0)
            {
                done(null);
                yield break;
            }
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                answer.Substring(rows), "\"name\":\"((?:[^\"\\\\]|\\\\.)*)\""))
            {
                string name = System.Text.RegularExpressions.Regex.Unescape(m.Groups[1].Value);
                if (Clean(name).ToLowerInvariant() == wanted)
                {
                    done(true);
                    yield break;
                }
            }
            done(false);
        }
    }

    private static IEnumerator Send(string json, string nickname)
    {
        LastStatus = "기록 저장 중…";
        using (UnityWebRequest request = new UnityWebRequest(WebAppUrl, UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 20;
            yield return request.SendWebRequest();
            string answer = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            if (request.result == UnityWebRequest.Result.Success && answer.Contains("\"ok\":true"))
            {
                LastStatus = "기록을 저장했습니다.";
                Debug.Log("[GameRecord] 기록 저장: " + answer);
                yield return FetchRank(nickname);
            }
            else
            {
                LastStatus = "기록을 저장하지 못했습니다.";
                Debug.LogWarning("[GameRecord] 기록 저장 실패: " + request.error + " / " + answer);
                SetRank(-1, 0);
            }
        }
    }

    // 씬이 바뀌어도 살아 있는 실행기: 기록 보내기 + 하트가 줄어드는 것 지켜보기 (팀원 HeartManager는 안 건드림)
    private sealed class Runner : MonoBehaviour
    {
        private static Runner instance;
        private HeartManager watched;
        private int lastHp;

        public static Runner Instance
        {
            get
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("기록 (GameRecord)");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<Runner>();
                }
                return instance;
            }
        }

        public void ResetHeartWatch()
        {
            watched = null;
        }

        private void Update()
        {
            if (IsRunning)
                CheckHearts();
        }

        public void CheckHearts()
        {
            if (watched == null)
            {
                watched = FindFirstObjectByType<HeartManager>();
                if (watched != null)
                    lastHp = watched.HP;   // 새로 찾은 하트는 지금 값부터 (씬을 다시 불러올 때 5로 돌아가는 것 무시)
                return;
            }
            int hp = watched.HP;
            if (hp < lastHp)
                OnHeartLost(lastHp - hp);
            lastHp = hp;
        }
    }
}

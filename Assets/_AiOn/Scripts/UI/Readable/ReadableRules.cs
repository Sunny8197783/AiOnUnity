// Small pure rules of the readable story surfaces (EditMode-tested, no UnityEngine): how fast a talk line types itself
// out, how long a toast stays up, how card paragraphs stagger in, which icon a choice gets from its words, whose voice a
// talk box speaks in, and where keyboard focus goes in a choice list.
using System;
using System.Collections.Generic;

namespace AiOn.UI.Readable
{
    /// <summary>
    /// The talk line's typewriter: about 45 letters a second, with a short breath after a sentence. One press completes
    /// the line, the next advances. Off under 움직임 줄이기 and in the low-vision profile (the voice reads the whole line).
    /// </summary>
    public static class TalkReveal
    {
        public const float Cps = 45f, SentencePause = 0.16f, CommaPause = 0.06f;

        public static bool Enabled(bool reduceMotion, bool lowVision) => !reduceMotion && !lowVision;

        static float Pause(char c) => c == '.' || c == '?' || c == '!' || c == '…' ? SentencePause : c == ',' || c == '·' || c == '—' ? CommaPause : 0f;

        /// <summary>Letters showing t seconds in (visibleText: the line without tags).</summary>
        public static int Count(string visibleText, float t, float cps = Cps)
        {
            if (string.IsNullOrEmpty(visibleText)) return 0;
            if (cps <= 0) return visibleText.Length;
            float at = 0, step = 1f / cps;
            for (int i = 0; i < visibleText.Length; i++)
            {
                at += step;                       // letter i shows at this time
                if (at > t) return i;
                at += Pause(visibleText[i]);      // the breath comes after the mark
            }
            return visibleText.Length;
        }

        /// <summary>Seconds until the whole line shows.</summary>
        public static float Duration(string visibleText, float cps = Cps)
        {
            if (string.IsNullOrEmpty(visibleText) || cps <= 0) return 0;
            float at = 0, step = 1f / cps;
            for (int i = 0; i < visibleText.Length; i++)
            {
                at += step;
                if (i < visibleText.Length - 1) at += Pause(visibleText[i]);
            }
            return at;
        }
    }

    /// <summary>A toast stays long enough to be read: never shorter than 1.4 s plus 55 ms a letter (that floor stops at 9 s).</summary>
    public static class ReadTime
    {
        public const int BaseMs = 1400, PerCharMs = 55, CapMs = 9000;

        /// <summary>The time on screen for a toast the caller asked to show for callerMs.</summary>
        public static int ToastMs(int callerMs, string text)
        {
            int floor = Math.Min(CapMs, BaseMs + PerCharMs * ReadableText.VisibleLength(text));
            return Math.Max(callerMs, floor);
        }
    }

    /// <summary>Card paragraphs come in one after another over a few hundred milliseconds (not at all under 움직임 줄이기).</summary>
    public static class StaggerMath
    {
        public const float Step = 0.07f, Fade = 0.2f, MaxDelay = 0.42f;

        public static float Delay(int index) => Math.Min(Math.Max(0, index) * Step, MaxDelay);

        /// <summary>Opacity of paragraph index t seconds after the card opened (ease-out).</summary>
        public static float Alpha(float t, int index)
        {
            float k = (t - Delay(index)) / Fade;
            if (k <= 0) return 0;
            if (k >= 1) return 1;
            float u = 1 - k;
            return 1 - u * u * u;
        }

        /// <summary>Seconds until every one of count paragraphs is fully shown.</summary>
        public static float Total(int count) => count <= 0 ? 0 : Delay(count - 1) + Fade;
    }

    /// <summary>
    /// The icon beside a choice, picked from its words by a short table (first match wins; nothing when no word matches).
    /// A key starting with ^ must begin a word, so "문을 연다" finds the door and "안내문을 읽는다" does not.
    /// </summary>
    public static class ChoiceIcons
    {
        static readonly (string icon, string[] keys)[] Table =
        {
            ("phone", new[] { "전화", "신고", "통화", "연락" }),
            ("message", new[] { "문자", "메시지", "답장", "쪽지", "메모", "적는", "적어" }),
            ("radio", new[] { "라디오", "방송", "뉴스", "주파수" }),
            ("bag", new[] { "가방", "배낭", "챙긴", "챙겨", "^짐을" }),
            ("stairs", new[] { "계단" }),
            ("lift", new[] { "엘리베이터", "승강기" }),
            ("light", new[] { "손전등", "불빛", "촛불", "불을 켠", "불을 켜" }), // before fire: "촛불을 끈다" is about a light
            ("fire", new[] { "소화기", "불이야", "화재", "불을 끈", "불을 끄" }),
            ("water", new[] { "급수", "생수", "^물을", "^물 ", "마신" }),
            ("aid", new[] { "구급", "응급", "심폐", "가슴압박", "^약을", "병원" }),
            ("power", new[] { "차단기", "전기", "충전", "배터리", "콘센트" }),
            ("valve", new[] { "가스", "밸브" }),
            ("door", new[] { "현관", "출입구", "입구", "노크", "두드", "^문을", "^문 ", "^문에", "^문으로", "^문이" }),
            ("car", new[] { "버스", "택시", "운전", "^차를", "^차로", "^차에" }),
            ("map", new[] { "지도", "경로", "우회", "^길을", "^길로" }),
            ("people", new[] { "함께", "같이", "돕", "도와", "부축", "이웃" }),
            ("wait", new[] { "기다", "지켜본", "나중에", "잠시", "머문", "남는다", "남겠", "쉰다", "쉬겠" }),
            ("talk", new[] { "묻는", "물어", "말한", "말을", "이야기", "알린", "알려", "외친", "부른", "대답" }),
            ("look", new[] { "살핀", "살펴", "확인", "읽는", "읽기", "본다", "찾아" }),
            ("go", new[] { "대피", "나간", "나가", "밖으로", "이동", "옮긴", "내려간", "올라간", "간다", "갈게", "가겠", "뛴다", "달린" }),
        };

        /// <summary>The icon names the table can give.</summary>
        public static IEnumerable<string> Icons { get { foreach (var row in Table) yield return row.icon; } }

        /// <summary>The icon for a choice label, or null.</summary>
        public static string For(string label)
        {
            if (string.IsNullOrEmpty(label)) return null;
            string text = ReadableText.Strip(label);
            foreach (var (icon, keys) in Table)
                foreach (var key in keys)
                    if (Has(text, key)) return icon;
            return null;
        }

        /// <summary>
        /// The icons of one list, row by row (null: none). A choice that cannot be picked gets none: its label already
        /// carries its mark ("✓" taken, "⊘" locked). When any row has an icon the list keeps an icon column, and the
        /// rows without one leave their cell empty so the labels line up.
        /// </summary>
        public static string[] ForList(IReadOnlyList<string> labels, IReadOnlyList<bool> disabled)
        {
            int n = labels?.Count ?? 0;
            var icons = new string[n];
            for (int i = 0; i < n; i++)
                icons[i] = disabled != null && i < disabled.Count && disabled[i] ? null : For(labels[i]);
            return icons;
        }

        static bool Has(string text, string key)
        {
            bool wordStart = key[0] == '^';
            string k = wordStart ? key.Substring(1) : key;
            int at = -1;
            while ((at = text.IndexOf(k, at + 1, StringComparison.Ordinal)) >= 0)
            {
                if (!wordStart || at == 0) return true;
                char before = text[at - 1];
                if (char.IsWhiteSpace(before) || before == '"' || before == '(' || before == '·' || before == '“' || before == '\'') return true;
            }
            return false;
        }
    }

    /// <summary>Whose voice a talk box speaks in: it tints the speaker plate and the bar down the box's left edge.</summary>
    public enum TalkVoice
    {
        /// <summary>Someone in the scene (the default).</summary>
        Person,
        /// <summary>정민, the player.</summary>
        Self,
        /// <summary>A choice the player makes alone ("판단").</summary>
        Judgement,
        /// <summary>A phone: a text, a call, a feed.</summary>
        Device,
        /// <summary>A broadcast, a notice board, a sign.</summary>
        Official,
        /// <summary>The scene itself: looking at a place or a thing.</summary>
        Scene,
        /// <summary>The explanation after a wrong pick (TalkOptions.Tone "miss").</summary>
        Miss,
    }

    public static class TalkLook
    {
        static readonly string[] DeviceWords = { "문자", "전화", "통화", "SNS", "단톡", "메신저", "휴대폰" };
        static readonly string[] OfficialWords = { "방송", "라디오", "안내", "게시판", "뉴스", "표지", "재난" };
        static readonly string[] SceneWords = { "살펴보기", "혼잣말", "생각" };

        public static TalkVoice Voice(string speaker, string role, string tone)
        {
            if (tone == "miss") return TalkVoice.Miss;
            if (speaker == "판단" || role == "판단") return TalkVoice.Judgement;
            string both = (speaker ?? "") + "\n" + (role ?? "");
            if (Any(both, DeviceWords)) return TalkVoice.Device;
            if (Any(both, OfficialWords)) return TalkVoice.Official;
            if (Any(role ?? "", SceneWords)) return TalkVoice.Scene;
            if (speaker == "정민") return TalkVoice.Self;
            return TalkVoice.Person;
        }

        /// <summary>The voice's colour (the toast labels' palette, so a source reads the same on every surface).</summary>
        public static string Hex(TalkVoice voice) => voice switch
        {
            TalkVoice.Miss => "#f2b33d",
            TalkVoice.Self => "#ffd27f",
            TalkVoice.Device => "#8cc2ff",
            TalkVoice.Official => "#6fe0d2",
            TalkVoice.Scene => "#c4cbce",
            _ => "#3dc7b5",
        };

        static bool Any(string text, string[] words)
        {
            foreach (var w in words) if (text.IndexOf(w, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>Up to this many lines the "i / n" counter is drawn as pips; longer talks keep the numbers.</summary>
        public const int MaxPips = 10;
        public static bool Pips(int lines) => lines > 1 && lines <= MaxPips;
    }

    /// <summary>The small icon on a toast, by its label.</summary>
    public static class ToastLook
    {
        public static string Icon(string label) => label switch
        {
            "official" => "news", "site" => "look", "neighbor" => "people", "rumor" => "question", _ => "memo",
        };
    }

    /// <summary>Keyboard and pad focus in a choice list: it steps over the choices that cannot be picked and wraps.</summary>
    public static class ChoiceFocus
    {
        /// <summary>The next open choice from focus (-1: none yet) in direction dir (+1 down, -1 up); -1 when none is open.</summary>
        public static int Step(int focus, IReadOnlyList<bool> open, int dir)
        {
            int n = open?.Count ?? 0;
            if (n == 0 || dir == 0) return focus;
            int at = focus < 0 ? (dir > 0 ? -1 : n) : focus;
            for (int i = 0; i < n; i++)
            {
                at = ((at + dir) % n + n) % n;
                if (open[at]) return at;
            }
            return -1;
        }
    }
}

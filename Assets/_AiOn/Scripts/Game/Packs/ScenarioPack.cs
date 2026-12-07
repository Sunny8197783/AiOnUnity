// Scenario pack (contract: AiOnScenarioStudio docs/audit-v4/pack-contract.md, copy in Docs/SCENARIO_PACKS.md): one JSON file
// in Resources/ScenarioPacks/ that adds a pre-alarm planner action (or an evening interlude) with beats and minigames, new
// deeds, new endings and addon lines for existing endings. Plain data here (no UnityEngine): ScenarioPackParser reads it,
// PackValidator checks it, ScenarioPacks registers it, Story/Packs/PackRunner plays it.
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.Packs
{
    /// <summary>A pack as authored (contract §2). Unknown fields are ignored; missing lists are empty after parsing.</summary>
    public sealed class ScenarioPack
    {
        public const string FormatName = "aion-scenario-pack";
        public const int FormatVersion = 1;

        [JsonProperty("format")] public string Format;
        [JsonProperty("version")] public int Version;
        [JsonProperty("id")] public string Id;
        [JsonProperty("title")] public string Title;
        [JsonProperty("summary")] public string Summary;
        [JsonProperty("createdAt")] public string CreatedAt;
        /// <summary>Optional provenance ({ projectId, scenarioId }); never shown.</summary>
        [JsonProperty("studio")] public JObject Studio;
        [JsonProperty("hook")] public PackHook Hook;
        [JsonProperty("deeds")] public List<PackDeed> Deeds = new();
        [JsonProperty("beats")] public List<PackBeat> Beats = new();
        [JsonProperty("endings")] public List<PackEnding> Endings = new();
        [JsonProperty("endingAddons")] public List<PackAddon> EndingAddons = new();
        /// <summary>Exact line -> its plain wording (like facts-ext.json "plain").</summary>
        [JsonProperty("plain")] public Dictionary<string, string> Plain = new();

        public bool IsPrepAction => Hook != null && Hook.Kind == PackHook.PrepAction;
        public bool IsEveInterlude => Hook != null && Hook.Kind == PackHook.EveInterlude;

        /// <summary>Empty lists for missing ones (a JSON null or an absent field), all the way down.</summary>
        public ScenarioPack Normalize()
        {
            Deeds ??= new List<PackDeed>(); Beats ??= new List<PackBeat>(); Endings ??= new List<PackEnding>();
            EndingAddons ??= new List<PackAddon>(); Plain ??= new Dictionary<string, string>();
            Deeds.RemoveAll(x => x == null); Beats.RemoveAll(x => x == null); Endings.RemoveAll(x => x == null); EndingAddons.RemoveAll(x => x == null);
            foreach (var d in Deeds) { d.W ??= new Dictionary<string, int>(); d.Facts ??= new List<string>(); }
            foreach (var b in Beats) b.Normalize();
            foreach (var e in Endings)
            {
                e.Paths ??= new List<string>(); e.Requires ??= new List<string>(); e.Need ??= new List<PackNeed>(); e.Lines ??= new List<PackLine>();
                e.Facts ??= new List<string>(); e.Need.RemoveAll(x => x == null); e.Lines.RemoveAll(x => x == null);
                if (e.Epilogue != null) e.Epilogue.Card ??= new List<string>();
            }
            return this;
        }
    }

    /// <summary>Where the pack plugs in before the alarm.</summary>
    public sealed class PackHook
    {
        public const string PrepAction = "prep_action", EveInterlude = "eve_interlude";
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("label")] public string Label;
        [JsonProperty("icon")] public string Icon;
        [JsonProperty("desc")] public string Desc;
        [JsonProperty("cost")] public int Cost;
    }

    public sealed class PackDeed
    {
        [JsonProperty("id")] public string Id;
        /// <summary>Axis -> weight (Deeds.AxisNames only).</summary>
        [JsonProperty("w")] public Dictionary<string, int> W = new();
        [JsonProperty("short")] public string Short;
        [JsonProperty("line")] public string Line;
        [JsonProperty("cue")] public string Cue;
        [JsonProperty("facts")] public List<string> Facts = new();
    }

    /// <summary>
    /// One beat (contract §3): every kind's fields in one class. card: Title Meta Body Button. talk: Speaker Role Lines
    /// Choices. facts: Title Ids. minigame: Template Title Intro Pass Outcomes and the template's own fields.
    /// </summary>
    public sealed class PackBeat
    {
        public const string Card = "card", Talk = "talk", Facts = "facts", Minigame = "minigame";
        public static readonly string[] Kinds = { Card, Talk, Facts, Minigame };
        public static readonly string[] Templates = { "classify", "quiz", "sequence", "spot", "judgement", "timed" };

        [JsonProperty("id")] public string Id;
        [JsonProperty("kind")] public string Kind;
        // card / facts / minigame
        [JsonProperty("title")] public string Title;
        [JsonProperty("meta")] public string Meta;
        [JsonProperty("body"), JsonConverter(typeof(PackLinesConverter))] public List<string> Body = new();
        [JsonProperty("button")] public string Button;
        // talk
        [JsonProperty("speaker")] public string Speaker;
        [JsonProperty("role")] public string Role;
        [JsonProperty("lines"), JsonConverter(typeof(PackLinesConverter))] public List<string> Lines = new();
        [JsonProperty("choices")] public List<PackChoice> Choices = new();
        // facts
        [JsonProperty("ids")] public List<string> Ids = new();
        // minigame
        [JsonProperty("template")] public string Template;
        [JsonProperty("intro"), JsonConverter(typeof(PackLinesConverter))] public List<string> Intro = new();
        [JsonProperty("pass")] public int Pass;
        [JsonProperty("outcomes")] public PackOutcomes Outcomes;
        /// <summary>0..3 fact ids the whole minigame rests on (cited after it with the per-item facts): the only way a
        /// classify, judgement or timed minigame, whose rows carry no fact, can cite one.</summary>
        [JsonProperty("facts")] public List<string> MinigameFacts = new();
        // classify
        [JsonProperty("labels")] public List<PackLabel> Labels = new();
        // classify / quiz
        [JsonProperty("items")] public List<PackItem> Items = new();
        // sequence
        [JsonProperty("prompt")] public string Prompt;
        [JsonProperty("steps")] public List<PackStep> Steps = new();
        // spot
        [JsonProperty("scene")] public string Scene;
        [JsonProperty("hotspots")] public List<PackHotspot> Hotspots = new();
        [JsonProperty("need")] public int Need;
        // judgement
        [JsonProperty("rounds")] public List<PackRound> Rounds = new();
        // timed
        [JsonProperty("minutes")] public int Minutes;
        [JsonProperty("actions")] public List<PackAction> Actions = new();

        internal void Normalize()
        {
            Body ??= new List<string>(); Lines ??= new List<string>(); Choices ??= new List<PackChoice>(); Ids ??= new List<string>(); MinigameFacts ??= new List<string>();
            Intro ??= new List<string>(); Labels ??= new List<PackLabel>(); Items ??= new List<PackItem>(); Steps ??= new List<PackStep>();
            Hotspots ??= new List<PackHotspot>(); Rounds ??= new List<PackRound>(); Actions ??= new List<PackAction>();
            Choices.RemoveAll(x => x == null); Labels.RemoveAll(x => x == null); Items.RemoveAll(x => x == null); Steps.RemoveAll(x => x == null);
            Hotspots.RemoveAll(x => x == null); Rounds.RemoveAll(x => x == null); Actions.RemoveAll(x => x == null);
            foreach (var c in Choices) c.Normalize();
            foreach (var i in Items) { i.Options ??= new List<PackOption>(); i.Options.RemoveAll(x => x == null); }
            foreach (var r in Rounds) { r.Lines ??= new List<string>(); r.Choices ??= new List<PackChoice>(); r.Choices.RemoveAll(x => x == null); foreach (var c in r.Choices) c.Normalize(); }
            foreach (var a in Actions) a.Feedback ??= new List<string>();
        }
    }

    /// <summary>A choice in a talk or a judgement round, and what picking it does.</summary>
    public sealed class PackChoice
    {
        public static readonly string[] KindNames = { "good", "ok", "rethink" };
        [JsonProperty("id")] public string Id;
        [JsonProperty("label")] public string Label;
        /// <summary>good | ok | rethink</summary>
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("feedback"), JsonConverter(typeof(PackLinesConverter))] public List<string> Feedback = new();
        [JsonProperty("deed")] public string Deed;
        /// <summary>Know keys (stored as pk.&lt;packId&gt;.&lt;key&gt;) -> a string, number or bool.</summary>
        [JsonProperty("know")] public Dictionary<string, JToken> Know;
        /// <summary>tension | fatigue -> -20..20</summary>
        [JsonProperty("stat")] public Dictionary<string, int> Stat;

        internal void Normalize() => Feedback ??= new List<string>();
    }

    /// <summary>What a minigame grade does (contract §3.1).</summary>
    public sealed class PackEffect
    {
        [JsonProperty("deed")] public string Deed;
        [JsonProperty("know")] public Dictionary<string, JToken> Know;
        [JsonProperty("stat")] public Dictionary<string, int> Stat;
        [JsonProperty("toast")] public string Toast;
    }

    public sealed class PackOutcomes
    {
        [JsonProperty("good")] public PackEffect Good;
        [JsonProperty("ok")] public PackEffect Ok;
        [JsonProperty("rethink")] public PackEffect Rethink;

        public PackEffect Of(string grade) => grade == "good" ? Good : grade == "ok" ? Ok : grade == "rethink" ? Rethink : null;
    }

    public sealed class PackLabel
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("label")] public string Label;
    }

    /// <summary>A classify item (From Text Answer Why) or a quiz item (Prompt Options Correct Why Fact).</summary>
    public sealed class PackItem
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("from")] public string From;
        [JsonProperty("text")] public string Text;
        [JsonProperty("answer")] public string Answer;
        [JsonProperty("why")] public string Why;
        [JsonProperty("prompt")] public string Prompt;
        [JsonProperty("options")] public List<PackOption> Options = new();
        [JsonProperty("correct")] public string Correct;
        [JsonProperty("fact")] public string Fact;
    }

    public sealed class PackOption
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("text")] public string Text;
    }

    public sealed class PackStep
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("label")] public string Label;
        [JsonProperty("why")] public string Why;
        [JsonProperty("fact")] public string Fact;
    }

    public sealed class PackHotspot
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("label")] public string Label;
        [JsonProperty("hazard")] public bool Hazard;
        [JsonProperty("why")] public string Why;
        [JsonProperty("fact")] public string Fact;
    }

    public sealed class PackRound
    {
        [JsonProperty("speaker")] public string Speaker;
        [JsonProperty("role")] public string Role;
        [JsonProperty("lines"), JsonConverter(typeof(PackLinesConverter))] public List<string> Lines = new();
        [JsonProperty("choices")] public List<PackChoice> Choices = new();
    }

    public sealed class PackAction
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("label")] public string Label;
        [JsonProperty("minutes")] public int Minutes;
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("feedback"), JsonConverter(typeof(PackLinesConverter))] public List<string> Feedback = new();
    }

    public sealed class PackEnding
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("title")] public string Title;
        [JsonProperty("place")] public string Place;
        [JsonProperty("hint")] public string Hint;
        [JsonProperty("paths")] public List<string> Paths = new();
        [JsonProperty("requires")] public List<string> Requires = new();
        [JsonProperty("need")] public List<PackNeed> Need = new();
        [JsonProperty("lines")] public List<PackLine> Lines = new();
        [JsonProperty("facts")] public List<string> Facts = new();
        [JsonProperty("epilogue")] public PackEpilogue Epilogue;
    }

    public sealed class PackNeed
    {
        [JsonProperty("axis")] public string Axis;
        [JsonProperty("min")] public int Min;
    }

    /// <summary>An ending line, shown only when the run holds <see cref="If"/> (a deed id) when it is set.</summary>
    public sealed class PackLine
    {
        [JsonProperty("if")] public string If;
        [JsonProperty("text")] public string Text;
    }

    public sealed class PackEpilogue
    {
        [JsonProperty("card"), JsonConverter(typeof(PackLinesConverter))] public List<string> Card = new();
    }

    /// <summary>An extra line for an existing ending, shown when the run holds the deed <see cref="If"/>.</summary>
    public sealed class PackAddon
    {
        [JsonProperty("ending")] public string Ending;
        [JsonProperty("if")] public string If;
        [JsonProperty("text")] public string Text;
    }

    /// <summary>A pack the parser could not read: the reason is English, for the "[packs] id: reason" warning.</summary>
    public sealed class PackException : Exception
    {
        public PackException(string message) : base(message) { }
        public PackException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>A list of lines, also read from one string (one line) or null (none). Anything else is a shape error.</summary>
    public sealed class PackLinesConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType) => objectType == typeof(List<string>);

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            var t = JToken.Load(reader);
            switch (t.Type)
            {
                case JTokenType.Null: case JTokenType.Undefined: return null;
                case JTokenType.String: return new List<string> { (string)t };
                case JTokenType.Array:
                    var list = new List<string>();
                    foreach (var x in t)
                    {
                        if (x.Type != JTokenType.String) throw new JsonSerializationException($"a line must be a string, got {x.Type} at {x.Path}");
                        list.Add((string)x);
                    }
                    return list;
                default: throw new JsonSerializationException($"lines must be a string or an array of strings, got {t.Type} at {t.Path}");
            }
        }

        public override bool CanWrite => true;

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            if (value is not List<string> l) { writer.WriteNull(); return; }
            writer.WriteStartArray();
            foreach (var s in l) writer.WriteValue(s);
            writer.WriteEndArray();
        }
    }
}

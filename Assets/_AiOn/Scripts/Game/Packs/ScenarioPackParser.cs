using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.Packs
{
    /// <summary>
    /// Reads a scenario pack file. Throws <see cref="PackException"/> (English reason) for text that is not one JSON object
    /// of format "aion-scenario-pack" version 1, or whose fields have the wrong JSON types. Lengths, ids and references are
    /// <see cref="PackValidator"/>'s job: a pack that parses can still be rejected.
    /// </summary>
    public static class ScenarioPackParser
    {
        static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            DateParseHandling = DateParseHandling.None,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Include,
        });

        public static ScenarioPack Parse(string json)
        {
            json = json?.TrimStart('﻿'); // a byte order mark is not content
            if (string.IsNullOrWhiteSpace(json)) throw new PackException("the file is empty");
            JToken token;
            try
            {
                using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None, FloatParseHandling = FloatParseHandling.Double, SupportMultipleContent = true };
                token = JToken.ReadFrom(reader, new JsonLoadSettings { CommentHandling = CommentHandling.Ignore, DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                while (reader.Read())
                    if (reader.TokenType != JsonToken.Comment) throw new PackException("trailing content after the JSON object");
            }
            catch (JsonException e) { throw new PackException("not valid JSON: " + e.Message, e); }
            return Parse(token);
        }

        /// <summary>The pack from parsed JSON (same checks as <see cref="Parse(string)"/>).</summary>
        public static ScenarioPack Parse(JToken token)
        {
            if (token is not JObject o) throw new PackException("the pack must be a JSON object");
            var format = o["format"];
            if (format == null || format.Type != JTokenType.String || (string)format != ScenarioPack.FormatName)
                throw new PackException($"format must be \"{ScenarioPack.FormatName}\"");
            var version = o["version"];
            if (version == null || version.Type != JTokenType.Integer || (long)version != ScenarioPack.FormatVersion)
                throw new PackException($"version must be {ScenarioPack.FormatVersion}");
            try
            {
                var pack = o.ToObject<ScenarioPack>(Serializer) ?? throw new PackException("the pack is empty");
                return pack.Normalize();
            }
            catch (PackException) { throw; }
            catch (Exception e) when (e is JsonException || e is FormatException || e is InvalidCastException || e is ArgumentException || e is OverflowException)
            {
                throw new PackException("a field has the wrong type: " + e.Message, e);
            }
        }
    }
}

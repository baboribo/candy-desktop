using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Candy.Desktop.Logic;

internal sealed record LyricLine(string Original, string Reading, string Translation, string Background, string Singer, long? Start, long? End);
internal sealed record VideoCut(long From, long To, long At);

internal sealed class LyricsDocument
{
    public required int Revision { get; init; }
    public required List<LyricLine> Lines { get; init; }
    public required bool Direct { get; init; }
    public required List<VideoCut> Cuts { get; init; }
    public bool CanSync { get; private init; }
    public string Credit { get; private init; } = "";

    public static LyricsDocument Parse(JsonElement answer, string videoId)
    {
        var doc = Field(answer, "doc");
        var number = Milliseconds(answer, "number");
        if (number is null || Milliseconds(doc, "format") != 3 || Field(doc, "lines").ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("지원하지 않는 Candy 가사 형식입니다.");
        var cast = new Dictionary<string, string>();
        if (Field(answer, "singers") is { ValueKind: JsonValueKind.Array } singers)
            foreach (var s in singers.EnumerateArray())
                if (Text(s, "ref") is { Length: > 0 } id)
                    cast[id] = Text(s, "name_ko") is { Length: > 0 } ko ? ko : Text(s, "name");
        bool limited = Text(answer, "ai") == "blocked";
        List<LyricLine> lines = [];
        foreach (var line in Field(doc,"lines").EnumerateArray())
        {
            var (original, reading) = Parts(Text(line,"text"));
            var start = Milliseconds(line, "start");
            if (original.Length == 0 && start == null) continue;
            var bg = Field(line, "bg");
            var (backText, backReading) = Parts(Text(bg, "text"));
            var background = string.Join("  ·  ", new[] { backText, Allowed(bg,"reading", limited) ? backReading : "",
                Allowed(bg,"tr", limited) ? Text(bg, "tr") : "" }.Where(s => s.Length > 0));
            string singer = Field(line,"singers") is { ValueKind: JsonValueKind.Array } refs ?
                string.Join(" · ", refs.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.String)
                    .Select(r => cast.GetValueOrDefault(r.GetString()!, "")).Where(n => n.Length > 0)) : "";
            lines.Add(new LyricLine(original, Allowed(line, "reading", limited) ? reading : "",
                Allowed(line, "tr", limited) ? Text(line, "tr") : "", background, singer, start, Milliseconds(line, "end")));
        }
        var map = Field(answer, "video_timing");
        var main = Field(answer, "main_video_id");
        var direct = Text(answer, "main_video_id") == videoId ||
            (main.ValueKind == JsonValueKind.Undefined && map.ValueKind == JsonValueKind.Undefined);
        var cuts = CutsFor(Field(map, videoId));
        var credits = new List<string>();
        if (Text(answer,"lyrics_source") is { Length: >0 } source) credits.Add(source);
        if (Field(answer,"lyrics_credits") is { ValueKind: JsonValueKind.Array } list)
            foreach (var credit in list.EnumerateArray())
                if (Text(credit,"name") is { Length: >0 } name)
                    credits.Add((Text(credit,"role") + " " + name).Trim());
        if (Text(answer,"lyrics_source_url") is { Length: > 0 } url) credits.Add(url);
        return new LyricsDocument { Revision = (int)number, Lines = lines, Direct = direct, Cuts = cuts,
            CanSync = (direct || cuts.Count > 0) && lines.Count > 0 && lines.All(l => l.Start != null),
            Credit = string.Join("  ·  ", credits) };
    }

    public int Active(double seconds)
    {
        if (!CanSync || !double.IsFinite(seconds)) return -1;
        var ms = (long)(seconds * 1000);
        var startBound = 0L;
        if (!Direct)
        {
            var cut = Cuts.FirstOrDefault(c => ms >= c.At && ms - c.At < c.To - c.From);
            if (cut == null) return -1;
            ms = cut.From + ms - cut.At;
            startBound = cut.From;
        }
        int match = -1;
        for (int i = 0; i < Lines.Count; i++)
        {
            var line = Lines[i];
            if (line.Start >= startBound && line.Start <= ms && (line.End == null || ms < line.End) &&
                (match < 0 || Lines[match].Start <= line.Start)) match = i;
        }
        return match;
    }

    public double? SeekTime(int index, double current)
    {
        if (!CanSync || Lines[index].Start is not long start) return null;
        if (Direct) return start / 1000d;
        // Prefer the current/closest occurrence when a music video repeats a section.
        return Cuts.Where(c => start >= c.From && start < c.To).Select(c => (double?)((c.At + start - c.From) / 1000d))
            .OrderBy(t => Math.Abs(t!.Value - current)).FirstOrDefault();
    }

    private static List<VideoCut> CutsFor(JsonElement raw)
    {
        List<VideoCut> cuts = [];
        if (raw.ValueKind != JsonValueKind.Array) return cuts;
        long lastEnd = 0;
        foreach (var row in raw.EnumerateArray())
        {
            if (Milliseconds(row, "song_from_ms") is not long from || Milliseconds(row,"song_to_ms") is not long to ||
                Milliseconds(row, "video_at_ms") is not long at || to <= from || at < lastEnd) return [];
            cuts.Add(new VideoCut(from, to, at));
            lastEnd = at + to - from;
        }
        return cuts;
    }

    private static bool Allowed(JsonElement line, string field, bool limited) =>
        !limited || Text(Field(Field(line,"prov"),field),"src") == "human";

    internal static JsonElement Field(JsonElement item, string field) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(field, out var result) ? result : default;
    internal static string Text(JsonElement item, string field) =>
        Field(item, field) is { ValueKind: JsonValueKind.String } s ? s.GetString() ?? "" : "";
    private static long? Milliseconds(JsonElement item, string field) =>
        Field(item,field) is { ValueKind: JsonValueKind.Number } n && n.TryGetInt32(out var value) && value >= 0 ? value : null;

    internal static (string Original, string Reading) Parts(string text)
    {
        var original = new StringBuilder();
        var caption = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length) { original.Append(text[++i]); continue; }
            if (c == '{')
            {
                var word = new StringBuilder();
                var reading = new StringBuilder();
                bool divider = false, matched = false;
                for (int j = i + 1; j < text.Length; j++)
                {
                    char part = text[j];
                    if (part == '\\' && j + 1 < text.Length) part = text[++j];
                    else if (part == '|' && !divider) { divider = true; continue; }
                    else if (part == '}' && divider)
                    {
                        original.Append(word);
                        if (reading.Length > 0)
                        {
                            if (caption.Length > 0) caption.Append(' ');
                            caption.Append(reading);
                        }
                        i = j;
                        matched = true;
                        break;
                    }
                    (divider ? reading : word).Append(part);
                }
                if (matched) continue;
            }
            original.Append(c);
        }
        return (original.ToString(), caption.ToString());
    }
}

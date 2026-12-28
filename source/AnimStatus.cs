using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace GrabbySlappy;

/// <summary>How far someone who said yes is - numbered as Plappy's packets have it (its JoinStage).</summary>
internal enum AnimStep { Looking, Missing, Preparing, Ready, Failed }

/// <summary>What a packet of Plappy's says about where it stands: the one who asked (how many take part, when it starts - 0:
/// not yet), or one who said yes (how far they are, why it failed).</summary>
internal sealed record AnimSays(bool Host, int People, long Start, AnimStep Step, string Why);

/// <summary>Someone your packet goes to: whether they've said yes, the last they said, whether their Plappy runs (null: not known).</summary>
internal sealed record AnimPerson(string Name, bool Yes, AnimSays? Says, bool? HasPlugin);

/// <summary>Status badge category for a Plappy partner animation row in the Right Now view.</summary>
internal enum AnimMark { Idle, Asked, Working, Ready, Playing, Over }

/// <summary>A row of Right Now.</summary>
internal sealed record AnimRow(AnimMark Mark, string What, string Rest);

// Where a partner animation of Plappy's stands, in words. No game access: tests/AnimStatus compiles this file.
internal static class AnimStatus {
    private const int PacketVersion = 2, WhyMost = 100;
    private const string Animation = "动画", YouAsked = "已邀请";

    /// <summary>Null: not a packet this knows how to read - then only what Slappy itself knows is shown.</summary>
    public static AnimSays? Read(string data) {
        try {
            using var document = JsonDocument.Parse(data);
            var root = document.RootElement;
            if(root.ValueKind != JsonValueKind.Object || root.GetProperty("v").GetInt32() != PacketVersion) return null;
            switch(root.GetProperty("k").GetString()) {
                case "h":
                    return new AnimSays(true, root.GetProperty("r").GetArrayLength(), root.GetProperty("t").GetInt64(), AnimStep.Preparing, string.Empty);
                case "j":
                    var step = (AnimStep)root.GetProperty("st").GetInt32();
                    var why = new string((root.GetProperty("w").GetString() ?? string.Empty).Where(c => !char.IsControl(c)).Take(WhyMost).ToArray()).Trim();
                    return Enum.IsDefined(step) ? new AnimSays(false, 0, 0, step, why) : null;
                default: return null;
            }
        } catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return null; }
    }

    /// <summary>Whether playing <paramref name="uid"/>'s would end one you're in or have asked for (<paramref name="to"/>: who you tell
    /// about it, null: nobody). Not when it's with them: two who ask each other at once end up in one of the two.</summary>
    public static bool Ends(string uid, IReadOnlyList<string>? to, AnimSays? mine) =>
        to != null && !to.Contains(uid) && mine is not { Host: false, Step: AnimStep.Failed };

    /// <summary>The one you're in or have asked for. <paramref name="title"/> null: you tell nobody about one - it plays only here, if
    /// it does (<paramref name="held"/>: Plappy has hold of someone).</summary>
    public static List<AnimRow> Rows(string? title, AnimSays? mine, IReadOnlyList<AnimPerson> people, bool held) {
        var rows = new List<AnimRow>();
        if(title == null) {
            if(held) rows.Add(new(AnimMark.Playing, Animation, "播放中"));
            return rows;
        }
        var name = title.Length > 0 ? $"\"{title}\"" : "某段动画";
        var names = Names(people.Select(p => p.Name).ToList());

        // (you said yes to someone's: they're the only one you tell)
        if(mine is { Host: false }) {
            var host = people.Count > 0 ? people[0].Says : null;
            if(mine.Step == AnimStep.Failed) rows.Add(new(AnimMark.Over, Animation, $"{name} 未能启动"));
            else if(host is { Host: true, Start: not 0 }) rows.Add(new(AnimMark.Playing, Animation, $"{name}：正与 {names}{More(host.People - 2)} 一起播放"));
            else rows.Add(new(mine.Step == AnimStep.Ready ? AnimMark.Ready : AnimMark.Working, Animation, $"{name}: " + mine.Step switch {
                AnimStep.Looking => "正在你的 Mod 中查找",
                AnimStep.Missing => $"你的 Mod 中没有该文件，等待 {names} 发送",
                AnimStep.Preparing => "正在就位",
                _ => $"你已就绪，等待 {names} 开始播放",
            }));
            return rows;
        }

        if(mine is { Start: not 0 }) { rows.Add(new(AnimMark.Playing, Animation, $"{name}：正与 {names} 一起播放")); return rows; }
        var unanswered = people.Count(p => !p.Yes);
        // (packets of a Plappy this doesn't know: who said yes, and whether it has hold of you, is known all the same)
        if(mine == null && unanswered == 0) {
            rows.Add(new(held ? AnimMark.Playing : AnimMark.Working, Animation, $"{name}：与 {names} {(held ? "正在播放" : "准备中")}"));
            return rows;
        }
        var what = unanswered > 0 ? YouAsked : Animation;
        if(people.All(p => p.Yes && p.Says?.Step == AnimStep.Ready)) rows.Add(new(AnimMark.Working, what, $"{name}：{names} 已就绪，正在为你调整位置"));
        else if(people.Count == 1) {
            var (mark, state) = Theirs(people[0]);
            rows.Add(new(mark, what, $"{name}: {people[0].Name} {state}"));
        } else {
            rows.Add(new(unanswered > 0 ? AnimMark.Asked : AnimMark.Working, what,
                unanswered > 0 ? $"{name}：{people.Count - unanswered} / {people.Count} 人已同意" : $"{name}：{people.Count(p => p.Says?.Step == AnimStep.Ready)} / {people.Count} 人已就绪"));
            foreach(var person in people) {
                var (mark, state) = Theirs(person);
                rows.Add(new(mark, string.Empty, $"{person.Name} {state}"));
            }
        }
        return rows;
    }

    private static (AnimMark Mark, string State) Theirs(AnimPerson person) => !person.Yes
        ? (AnimMark.Asked, person.HasPlugin == false ? "无法回应：对方未检测到 Plappy" : "尚未回应")
        : person.Says?.Step switch {
            AnimStep.Looking => (AnimMark.Working, "已同意，正在其 Mod 中查找"),
            AnimStep.Missing => (AnimMark.Working, "已同意，等待你发送文件"),
            AnimStep.Ready => (AnimMark.Ready, "已就绪"),
            AnimStep.Failed => (AnimMark.Over, "未能启动"),
            _ => (AnimMark.Working, "已同意，准备中"),
        };

    /// <summary>Nothing on: who could be asked (<paramref name="names"/>: near you, with Plappy, not denied).</summary>
    public static string Idle(bool connected, IReadOnlyList<string> names) => !connected
        ? "无（同步未连接，仅可单人播放）"
        : names.Count == 0 ? "无（附近没有可邀请的配对）" : $"无（可邀请 {Names(names)}）";

    public static string Names(IReadOnlyList<string> names) => names.Count switch {
        0 => "某人",
        1 => names[0],
        2 => $"{names[0]} 和 {names[1]}",
        _ => $"{names[0]}, {names[1]}{More(names.Count - 2)}",
    };

    private static string More(int count) => count > 0 ? $" 等另外 {count} 人" : string.Empty;
}

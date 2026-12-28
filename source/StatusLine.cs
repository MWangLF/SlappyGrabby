using System;
using System.Text;

namespace GrabbySlappy;

// The statuses there are, and one as the first line of a name plate's text: put before what's there, and taken off again. The game
// doesn't write a plate's text anew each time it's drawn again, so our own line may still be in it. (Only bytes here: no game needed.)
internal static class StatusLine {
    // (pairs are sent the place in this list: new ones only at the end, none moved. Adult: not on a Lalafell)
    internal static readonly (string Name, bool Adult)[] All = {
        (string.Empty, false),
        ("暂离", false), ("摸鱼中", false), ("话痨", false), ("求抱抱", false),
        ("咖啡爱好者", false), ("茶饮爱好者", false), ("能量饮料爱好者", false),
        ("一起抽根烟吗？", true), ("找酒友", true),
        ("寻欢作乐", true), ("寻 Sub", true), ("寻 Dom", true), ("自由使用", true), ("随时可约", true),
    };

    // (the game's own line break. No name or title has one, so nobody's called what a line of ours starts with)
    private static readonly byte[] Break = { 0x02, 0x10, 0x01, 0x03 };
    private static readonly byte[][] Lines = Array.ConvertAll(All, s => (byte[])[.. Encoding.UTF8.GetBytes(s.Name), .. Break]);

    /// <summary>The text without a line of ours.</summary>
    internal static ReadOnlySpan<byte> Without(ReadOnlySpan<byte> text) {
        for(var id = 1; id < Lines.Length; id++) if(text.StartsWith(Lines[id])) return text[Lines[id].Length..];
        return text;
    }

    /// <summary>The text with this status over it (0: none), ended with a 0 as the game has it.</summary>
    internal static byte[] With(int id, ReadOnlySpan<byte> text) => id == 0 ? [.. Without(text), 0] : [.. Lines[id], .. Without(text), 0];
}

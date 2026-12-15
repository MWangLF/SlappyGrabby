using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace GrabbySlappy;

internal enum ExposureSupport { Unknown, Missing, V1 }

// One ticket per real start (shared by every pulse, drop and strand), or per explicit state change.
// The id uses only a random session prefix and a private sequence, never actor or sync data.
internal sealed class ExposureTicket(ExposureSupport route, bool breed) {
    private static readonly string session = Guid.NewGuid().ToString("N");
    private static long serial;
    internal readonly string Id = $"{session}-{Interlocked.Increment(ref serial):x}";
    internal readonly ExposureSupport Route = route;
    internal readonly bool Breed = breed;
    private int sent;
    internal bool Claim() => Interlocked.Exchange(ref sent, 1) == 0;
}

// Passed from the UI's validated remote start to the bone thread. The 500 ms queue deadline
// for an actual skin contact starts at impact, not at the beginning of the multi-pulse action.
internal sealed class ExposureBurst(LinkEvent start) {
    private int hit;
    internal LinkEvent? Contact(nint from, nint target, long epoch, long now, string part) {
        if(start.Kind != LinkKind.Burst || start.Ticket?.Route != ExposureSupport.V1 || epoch == 0 || start.Epoch != epoch ||
           start.Display != from || start.On != target || from == target || now - start.At is < 0 or > 8500 ||
           Interlocked.Exchange(ref hit, 1) != 0) return null;
        return start with { Kind = LinkKind.Layer, At = now, Part = part };
    }
}

internal static class ExposureJson {
    // Match the receiver's ShotAim anchors only when the vertex has a definite side/facing.
    internal static string PartOf(string bone, float z) => bone switch {
        "j_f_ulip_01_l" or "j_f_ulip_01_r" or "j_f_dlip_01_l" or "j_f_dlip_01_r" => "mo",
        "j_mune_l" or "j_mune_r" => "ch",
        "j_sebo_a" when z > 0.3f => "st",
        "j_sebo_c" when z > 0.3f => "ch",
        "j_sebo_c" or "j_sebo_b" when z < -0.3f => "bk",
        "iv_shiri_l" or "iv_shiri_r" or "j_shiri_l" or "j_shiri_r" => "bt",
        "j_ude_a_l" or "j_ude_b_l" => "al", "j_ude_a_r" or "j_ude_b_r" => "ar",
        "j_asi_d_l" or "j_asi_e_l" => "fl", "j_asi_d_r" or "j_asi_e_r" => "fr",
        "j_asi_a_l" or "j_asi_b_l" => z > 0.3f ? "ll" : z < -0.3f ? "bl" : "",
        "j_asi_a_r" or "j_asi_b_r" => z > 0.3f ? "lr" : z < -0.3f ? "br" : "",
        _ => ""
    };

    private static bool ValidName(string value) => value.Length is > 0 and <= 64 && value.Trim() == value &&
        !value.EnumerateRunes().Any(r => r.Value is '@' or '|' or '/' or '\\' or ':' or 0xfffd ||
            Rune.GetUnicodeCategory(r) is UnicodeCategory.Control or UnicodeCategory.Format or
                UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);

    internal static string? Encode(LinkEvent e, string name, string world, bool allowBreed, long now) {
        if(e.Ticket is not { Route: ExposureSupport.V1 } ticket) return null;
        var source = e.Kind is LinkKind.Layer or LinkKind.Remote;
        if(source && (!ValidName(name) || !ValidName(world))) return null;
        var kind = e.Kind switch {
            LinkKind.Layer => "layer", LinkKind.Remote => "creampie", LinkKind.DripEnd => "drip-end",
            LinkKind.Clean => "clean", LinkKind.Reset => "reset", _ => null
        };
        if(kind == null) return null;
        var part = e.Kind switch {
            LinkKind.Layer => e.Part,
            LinkKind.Remote or LinkKind.DripEnd => e.Which switch { 0 => "pussy", 1 => "ass", _ => null },
            _ => ""
        };
        if(part == null || e.Kind == LinkKind.Layer && part is not ("" or "mo" or "ch" or "bk" or "st" or "bt" or "gr" or
            "al" or "ar" or "hl" or "hr" or "ll" or "lr" or "bl" or "br" or "fl" or "fr")) return null;
        var remainingSeconds = e.Kind == LinkKind.Remote ? 60 - (int)(Math.Max(0, now - e.At) / 1000) : 0;
        if(e.Kind == LinkKind.Remote && remainingSeconds is not (>= 1 and <= 60)) return null;
        var json = JsonSerializer.SerializeToUtf8Bytes(new {
            v = 1, plugin = "GrabbySlappyUI", eventId = ticket.Id, kind,
            sourceName = source ? name : "", sourceWorld = source ? world : "", part, remainingSeconds,
            allowBreed = allowBreed && ticket.Breed && e.Kind == LinkKind.Remote && e.Which == 0
        });
        return json.Length <= 2048 ? Encoding.UTF8.GetString(json) : null;
    }
}

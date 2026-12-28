namespace GrabbySlappy;

// What a vape's and a water pipe's four colours are called, and some that go together.
internal static partial class PropNames {
    internal static (string[] Parts, (string Name, string Dyes)[] Sets) RpGlassWords(string type) => type switch {
        "rp_vape" => (RpPodParts, RpPodSets), "rp_vapepen" => (RpPenParts, RpPenSets), _ => (RpPipeParts, RpPipeSets) };
    private static readonly string[] RpPodParts = { "机身", "面板", "金属", "烟油" }, RpPenParts = { "机身", "烟嘴", "金属", "烟油" }, RpPipeParts = { "玻璃", "边沿", "烟管与烟碗", "清水" };
    private static readonly (string, string)[] RpPodSets = {
        ("黑粉", "23252ce85a9bc9cdd4d97a1e"), ("纯黑", "1b1c202a2c323b3e44b8661a"), ("白金", "f1ede4e2c27ae3b65ae0a24a"), ("嫩粉", "f4b6ccfdeaf1e6dadff08fb4"), ("丁香紫", "bfaee68f74cfd5d8de9a6fd0"),
        ("薄荷", "a9dcc92f3a38d5d8de6fcfa8"), ("天蓝", "8fbfeaf3f7fbd5d8de5aa9e0"), ("红色", "b3182b1d1c20c9cdd4d8432f"), ("青柠", "23252cb6e03ac9cdd49bd22a"), ("日落", "3b2350f0803ce3b65af0506a"),
    };
    private static readonly (string, string)[] RpPenSets = {
        ("午夜蓝", "2a2f6b17181cc9cdd46fd0c4"), ("纯黑", "1b1c2017181c3b3e44b8661a"), ("白金", "f1ede4f1ede4e3b65ae0a24a"), ("嫩粉", "f4b6ccfff5f9e6dadff08fb4"), ("丁香紫", "bfaee6f4effcd5d8de9a6fd0"),
        ("薄荷", "a9dcc9f2fbf7d5d8de6fcfa8"), ("红色", "b3182b17181cc9cdd4d8432f"), ("紫色", "5a2a8c17181cb9a6e0c05ae0"), ("青柠", "23252c23252cb6e03a9bd22a"),
    };
    private static readonly (string, string)[] RpPipeSets = {
        ("透明", "dcebe8a9d3cbdcebe86cb9d2"), ("冰蓝", "cfe2f57fb4eacfe2f57fb4ea"), ("绿色", "cfe8d25fae78a9d8b48fc9a0"), ("粉色", "f7d6e2f0559ff7a9c9f0a6c2"), ("紫色", "ddcff28d5fd0c9b0ec9a7fd8"),
        ("琥珀", "f0dcbcd08a34e8c07ae0b060"), ("黑边", "dfe4e61b1b2055585c7fa9b8"), ("烟灰", "8a8f964a4e55a0a5ab6f8792"),
    };
}

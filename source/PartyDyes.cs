using System;

namespace GrabbySlappy;

/// <summary>What can be coloured on the party pack's things, and on the cups and cans there were: what each colour's for, some that go together.</summary>
internal static class PartyDyes {
    /// <summary>What its colours are called (as many as it has), and sets of them. Null: nothing to colour on that.</summary>
    internal static (string[] Parts, (string Name, string Dyes)[] Sets)? Words(string type) => type switch {
        "rp_ladle" or "rp_fork" or "rp_soupspoon" => (["金属"], [("钢色", "c4c8ccc4c8ccc4c8ccc4c8cc"), ("金色", "d9b45ac4c8ccc4c8ccc4c8cc"), ("玫瑰金", "d99a8ac4c8ccc4c8ccc4c8cc"), ("黑色", "2a2b30c4c8ccc4c8ccc4c8cc"), ("红铜", "b8703ec4c8ccc4c8ccc4c8cc")]),
        "rp_spatula" => (["金属", "手柄"], [("钢色", "c4c8cc3a2618c4c8cc3a2618"), ("红色", "c9ccd0b0242ac4c8cc3a2618"), ("黑色", "2a2b302a2b30c4c8cc3a2618"), ("金色", "d9b45a4a3020c4c8cc3a2618"), ("粉色", "c9ccd0f0a0b8c4c8cc3a2618")]),
        "rp_chopsticks" => (["筷身", "筷尾", "饰环"], [("竹木", "d9b07aa32626e7c14bd9b07a"), ("黑色", "26272bb0242ad9b45ad9b07a"), ("红色", "b0242a2a1a18e7c14bd9b07a"), ("玉色", "8fc4a43f6b4ae7c14bd9b07a"), ("粉色", "f4b6ccd0406afff3f8d9b07a")]),
        "rp_tankard" => (["杯身", "箍带", "把手"], [("锡色", "b9bcc0c9ccd0b9bcc0b9bcc0"), ("黄铜", "c9a25a8a6428c9a25ab9bcc0"), ("黑铁", "3b3d426a6d74383940b9bcc0"), ("红铜", "b8703e7a4322b8703eb9bcc0")]),
        "rp_woodmug" => (["木身", "箍环", "把手"], [("橡木", "9c63356d6a688a52299c6335"), ("深橡木", "5a3a263a3c405a3a269c6335"), ("樱桃木", "7c33224a4c527c33229c6335"), ("白桦木", "d8b88a55585ed8b88a9c6335"), ("金箍", "8a5229d9b45a6e3f1e9c6335")]),
        "rp_pot" => (["锅身", "锅沿", "握柄", "提手"], [("红色", "b3262b23262b8a5229aeb2b6"), ("黑色", "26272b55585e8a52298a8d94"), ("红铜", "b8703ed9a0704a3020c9a25a"), ("薄荷绿", "a9dcc92f6b4a8a5229aeb2b6"), ("钢色", "a8adb4c4c8cc2a2b30aeb2b6")]),
        "rp_bowl" => (["碗身", "碗沿"], [("白色", "f3f1ea3f6f9ef3f1eaf3f1ea"), ("红色", "b0242af3e6c8f3f1eaf3f1ea"), ("黑色", "26272bb0242af3f1eaf3f1ea"), ("薄荷绿", "a9dcc9f3f1eaf3f1eaf3f1ea"), ("蓝色", "2f4a7af3f1eaf3f1eaf3f1ea"), ("粉色", "f4b6ccfff3f8f3f1eaf3f1ea")]),
        "rp_plate" => (["盘身", "盘沿"], [("白色", "f6f5f1d9b25af6f5f1d9b25a"), ("黑色", "26272bd9b45af6f5f1d9b25a"), ("粉色", "f4b6ccfff3f8f6f5f1d9b25a"), ("蓝色", "f3f1ea2f66b0f6f5f1d9b25a"), ("薄荷绿", "a9dcc9f3f1eaf6f5f1d9b25a")]),
        "rp_tray_round" => (["盘面", "盘沿"], [("银色", "d3d7dbd3d7dbd3d7dbd3d7db"), ("金色", "d9b45ae8cd86d3d7dbd3d7db"), ("黑色", "2a2b3055585ed3d7dbd3d7db"), ("玫瑰金", "e0a898f0c8bcd3d7dbd3d7db"), ("红铜", "b8703ed9a070d3d7dbd3d7db")]),
        "rp_tray_wood" => (["盘面", "边框", "提手"], [("橡木", "8f5a2e6e3f1ed2a24a8f5a2e"), ("胡桃木", "5a38243a2418c9a25a8f5a2e"), ("白色", "f3f1eae2ded2b98a5a8f5a2e"), ("黑色", "2a2b301b1c20d9b45a8f5a2e"), ("松木", "d8b27ab98a4e55585e8f5a2e")]),
        "rp_tomato" => (["果皮", "果肉", "蒂叶"], [("红色", "c81e14e8892a3f7a24c81e14"), ("黄色", "f2c01ef4d86a3f7a24c81e14"), ("绿色", "7fae2cc8d86a3f7a24c81e14"), ("深紫红", "4a141ea83a3a3a5a24c81e14"), ("粉色", "f27ab0ffc8dc4f9a2cc81e14")]),
        "rp_carrot" => (["胡萝卜", "绿叶"], [("橙色", "ee7b1a4f9a2cee7b1aee7b1a"), ("紫色", "6a2a6e4f9a2cee7b1aee7b1a"), ("黄色", "f2c8384f9a2cee7b1aee7b1a"), ("白色", "f0e8d05fa83aee7b1aee7b1a"), ("红色", "b8301e3f7a24ee7b1aee7b1a")]),
        "rp_cake_choc" or "rp_cake_berry" or "rp_cake_lemon" => (["蛋糕", "奶油", "糖霜", "餐盘"], [("草莓", "f0c8a0fff3f0f08aa4f4f1ea"), ("抹茶", "8fae5af6f3e0a8c878f4f1ea"), ("蓝莓", "e8d8a8f1effa6a68b8f4f1ea"), ("红丝绒", "a4242cfbf4eafbf4eaf4f1ea"), ("午夜黑", "2a1c1af4f1ea2a2b3026272b")]),
        "rp_nuggets" => (["包装盒", "印花", "内衬"], [("红色", "d8342bfff3dcf3e6cfd8342b"), ("蓝色", "2f66b0fffffff4f1ead8342b"), ("黄色", "f2c01eb0242afff3dcd8342b"), ("粉色", "f0a0b8fffffffff3f8d8342b"), ("黑色", "1c1c20f2b32a55585ed8342b")]),
        "rp_noodles" => (["杯身", "印花", "条纹", "杯盖"], [("红色", "c8281efff1d6f2b32ad9dadd"), ("绿色", "1f6b4afff1d6f2d04ad9dadd"), ("紫色", "4b3f9af6d24af08ab4d9dadd"), ("黑色", "1c1c20e84a2af2b32a8a8d94"), ("蓝色", "2458b0f4f1eaf2b32ad9dadd")]),
        "rp_bike" => (["车架", "装饰", "皮革", "金属"], [("红色", "8e1f2423252a6e4424c6cace"), ("黑色", "1b1c208e1f242a2320a8adb4"), ("薄荷绿", "8fd3bcf4f1ea8a5a34d5d8de"), ("粉色", "f2a6bdf4f1eab98a6ad5d8de"), ("藏青", "22365ec9a25a5a3824c9a25a"), ("青柠绿", "a6d23a23252c23252cc9cdd4")]),
        "rp_skateboard" => (["板面", "图案", "轮子", "支架"], [("蓝色", "2f6fd0ffd23ff4f1eab9bdc2"), ("粉色", "f07aa8fff3f8fff3f8c9cdd4"), ("黑色", "1b1c20e8402a2c2d32c9cdd4"), ("紫色", "6a3fb890e84af4f1ea55585e"), ("木色", "c99a64533322f4f1eab9bdc2")]),
        "rp_scooter" => (["车身", "立杆", "握把", "金属"], [("青色", "23262b39c6b42a2c30b9bdc2"), ("粉色", "2a2b30f07aa82a2b30c9cdd4"), ("白色", "f1f1eef1f1ee2a2b30c9cdd4"), ("青柠绿", "23252ca6d23a23252c8a8d94"), ("红色", "1b1c20c4282e1b1c20a8adb4")]),
        "rp_grill" => (["盖子", "木饰", "金属"], [("红色", "b3262b8f5a2e9ea3a8b3262b"), ("黑色", "2a2b306a44288a8d94b3262b"), ("绿色", "2f6b4a8f5a2ea8adb4b3262b"), ("钢色", "c4c8cc55585ec4c8ccb3262b"), ("蓝色", "2f66b0b98a5aa8adb4b3262b"), ("粉色", "f07aa8f4e6d8c9cdd4b3262b")]),
        "rp_hottub" => (["木围", "内胆", "头枕", "池水"], [("木色", "7a4c2af3f3ef3a3d424fa9ba"), ("深色", "3a2a225a5e6623252c4a90b8"), ("派对", "26272bf3f3ef3a3d42c65ad8"), ("翠绿", "7a4c2af3f3ef3a3d425ab89a"), ("玫瑰", "8a5a4af6e6e6b87a88e88aa8")]),
        "rp_laptop" => (["机身", "标志", "屏幕", "文字"], [("灰色", "9da2a8f266a66f8fc9e8f0ff"), ("粉色", "f2b6c8fff3f8d86aa8fff3f8"), ("黑色", "1f20245aff8a2f7a4ad8ffe4"), ("金色", "e0c8a0fff3dc6a5a8af4f6fa"), ("白色", "f1f1ee9da2a86f8fc9e8f0ff")]),
        "rp_phone" => (["外壳", "卡片", "页面", "文字"], [("粉色", "f0b8d026324a121826f4f6fa"), ("黑色", "1b1c2026324a121826f4f6fa"), ("白色", "f1f1eee6e9f0fafbfd22262e"), ("薄荷绿", "a9dcc91f4038101c1ae6fff4"), ("紫色", "8a6ad83a2a60181026f4e8ff"), ("红色", "b0242a4a1a201a0e10ffe4d8")]),
        "rp_flipphone" => (["外壳", "按键", "挂环与挂饰", "屏幕"], [("粉色", "f27fb4f6f2ee6a2c55bfe9ff"), ("银色", "c4c8ccf4f6fa2a4a7acfe6ff"), ("黑色", "1b1c208a8d94b0242a8ad8ff"), ("红色", "b0242af4e0d83a1414ffcf8a"), ("蓝色", "5a8ad8f4f6fa1f2f5ad8ffe8")]),
        "rp_handcuffs" => (["金属", "内侧"], [("钢色", "cfd3d823242acfd3d823242a"), ("粉色", "f07aa8fff3f8cfd3d823242a"), ("黑色", "2a2b3055585ecfd3d823242a"), ("金色", "d9b45a4a3020cfd3d823242a"), ("红色", "b0242a23242acfd3d823242a")]),
        "rp_candle" => (["蜡体", "烛台"], [("白色", "f4ecd8c99a3cf4ecd8c99a3c"), ("红色", "b0242ac9a25af4ecd8c99a3c"), ("黑色", "2a2b308a8d94f4ecd8c99a3c"), ("粉色", "f4b6ccd5d8def4ecd8c99a3c"), ("蓝色", "3a5a9ac4c8ccf4ecd8c99a3c")]),
        "rp_candles" => (["蜡体", "托盘", "花瓣"], [("白色", "f4ecd8c99a3cb3101ff4ecd8"), ("红色", "b0242ac9a25af4ecd8f4ecd8"), ("黑色", "2a2b3055585e8a1a2af4ecd8"), ("粉色", "f4b6ccd5d8def07aa8f4ecd8"), ("蓝色", "8fb4e0c4c8ccf4f6faf4ecd8")]),
        "rp_partyballoon" or "rp_heartballoon" => (["气球", "气球绳"], [("红色", "d8202af4f1eae0263cf4f1ea"), ("粉色", "f27ab0f4f1eae0263cf4f1ea"), ("金色", "e0b040f4f1eae0263cf4f1ea"), ("蓝色", "3a7ae0f4f1eae0263cf4f1ea"), ("紫色", "8a4ad8f4f1eae0263cf4f1ea"), ("银色", "c9cdd48a8d94e0263cf4f1ea")]),
        "rp_snowball" => (["雪体", "阴影"], [("纯白", "f7fbffc9dcf0f7fbffc9dcf0"), ("冰蓝", "cfe8ff8fc0eaf7fbffc9dcf0"), ("淡粉", "ffd6e6f0a0c0f7fbffc9dcf0")]),
        "rp_tennisball" => (["球绒", "球缝"], [("黄色", "c9e83af4f4eec9e83af4f4ee"), ("粉色", "f27ab0f4f4eec9e83af4f4ee"), ("蓝色", "4aa0f0f4f4eec9e83af4f4ee"), ("橙色", "f0802af4f4eec9e83af4f4ee")]),
        "rp_greenscreen" => (["幕布", "支架"], [("绿色", "00b83fb4b8bc00b83fb4b8bc"), ("蓝色", "1a48e0b4b8bc00b83fb4b8bc"), ("品红", "e018b8b4b8bc00b83fb4b8bc"), ("黑色", "0a0a0c2a2b3000b83fb4b8bc"), ("白色", "fafafab4b8bc00b83fb4b8bc"), ("灰色", "8084882a2b3000b83fb4b8bc")]),
        "rp_mug" or "rp_cup" or "rp_espresso" or "rp_teacup" => (["杯身"], cups),
        "rp_teapot" => (["壶身", "壶盖"], cups),
        "rp_togo" => (["杯身", "杯盖", "杯套"], paper),
        "rp_can_cola" or "rp_can_citrus" or "rp_can_energy" => (["罐身", "印花", "条纹", "拉环"], cans),
        _ => null,
    };
    private static readonly (string Name, string Dyes)[]
        cups = [("白色", "f4f3eff4f3eff4f3eff4f3ef"), ("粉色", "f4b6ccf4b6ccf4b6ccf4b6cc"), ("薄荷绿", "a9dcc9a9dcc9a9dcc9a9dcc9"), ("天蓝", "8fbfea8fbfea8fbfea8fbfea"), ("黑色", "26272b26272b26272b26272b"), ("红色", "b0242ab0242ab0242ab0242a"), ("奶油黄", "f6e2a0f6e2a0f6e2a0f6e2a0"), ("丁香紫", "bfaee6bfaee6bfaee6bfaee6")],
        paper = [("白色", "f5f4f0f7f6f3f4f3eff5f4f0"), ("牛皮纸套", "f5f4f02a2320b98a5af5f4f0"), ("粉色", "f4b6ccfff3f8f08ab4f5f4f0"), ("黑色", "26272b26272bb98a5af5f4f0"), ("绿色", "f5f4f0f7f6f32f6b4af5f4f0")],
        cans = [("红色", "c4242cf4f1eaf4f1ead7d9dc"), ("蓝色", "2458b0f4f1ea8fbfead7d9dc"), ("绿色", "2f8a4af4f1eab6e03ad7d9dc"), ("粉色", "f27ab0fff3f8d0406ad7d9dc"), ("黑色", "1b1c2090e84a90e84a90e84a"), ("紫色", "6a3fb8f6d24af6d24ad7d9dc")];
}

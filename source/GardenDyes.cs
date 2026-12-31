namespace GrabbySlappy;

/// <summary>What can be coloured on pools, floats, the sauna, the fire's seats and the table: what each colour's for, some that go together.</summary>
internal static class GardenDyes {
    /// <summary>What its colours are called (as many as it has), and sets of them. Null: nothing to colour on that.</summary>
    internal static (string[] Parts, (string Name, string Dyes)[] Sets)? Words(string type) => type switch {
        "rp_pool_oval" => (["池壁", "扶手与立柱", "池底内衬", "池水"], [("石板灰", "4a4d52dcd9d0e9f1f22f9fd0"), ("钢灰", "cfcdc6e6e4dee9f1f22f9fd0"), ("石色", "a3988ad8d2c4e9f1f22f9fd0"), ("泻湖蓝", "8a6a48e8dcc4d8f0e82ac0b0"), ("粉色", "f4d0dcfff6f8fff0f4f07ab8"), ("暗夜", "1b1c223a3c44c8d4e02a4ad0"), ("葡萄紫", "3a2a4ad8ccecf0e8ff8a4ae0")]),
        "rp_jacuzzi" => (["木框", "内壳", "头枕", "池水"], [("灰色", "5a5f66f3f3ef3a3d424fa9ba"), ("木色", "7a4c2af3f3ef3a3d424fa9ba"), ("深色", "2a2b305a5e6623252c4a90b8"), ("派对紫", "26272bf3f3ef3a3d42c65ad8"), ("玫瑰粉", "8a5a4af6e6e6b87a88e88aa8")]),
        "rp_ring" => (["条纹", "底色"], [("红色", "e8434afbfaf5fbfaf5fbfaf5"), ("蓝色", "3a8ad8fbfaf5fbfaf5fbfaf5"), ("粉色", "f58ab4fbfaf5fbfaf5fbfaf5"), ("黄色", "f2c838fbfaf5fbfaf5fbfaf5"), ("黑色", "26272bfbfaf5fbfaf5fbfaf5")]),
        "rp_float_donut" => (["面团", "糖霜", "糖针 1", "糖针 2"], [("草莓", "d99a55f58ab8fff3a87fd8e8"), ("巧克力", "d99a555a3320fbfaf5f58ab4"), ("薄荷", "d99a558fd8bcfbfaf5f2c838"), ("香草", "8a5a34fbf0d8f58ab44fb8c9")]),
        "rp_float_duck" => (["鸭身", "鸭嘴", "眼睛"], [("黄色", "ffd21ff5852a1c1c22fbfaf5"), ("粉色", "f7a0c0f2862a1c1c22fbfaf5"), ("白色", "fbfaf5f2a02a1c1c22fbfaf5"), ("黑色", "2a2b30e84040fbfaf5fbfaf5")]),
        "rp_float_flamingo" => (["身体", "喙", "眼睛", "翅膀"], [("粉色", "ff7faefbfaf51c1c22ff9cc2"), ("白天鹅", "fbfaf5f2862a1c1c22fbfaf5"), ("黑天鹅", "2a2b30e84040fbfaf53a3d42"), ("珊瑚橘", "f58a6afbfaf51c1c22f7b08a")]),
        "rp_float_mattress" or "rp_float_lounger" or "rp_float_tray" => (["主色", "条纹"], [("蓝色", "35a7d8fbfaf5fbfaf5fbfaf5"), ("橙色", "f58a3afbfaf5fbfaf5fbfaf5"), ("粉色", "f58aa8fbfaf5fbfaf5fbfaf5"), ("青绿", "2fb5a0fbfaf5fbfaf5fbfaf5"), ("白色", "fbfaf54fb8c9fbfaf5fbfaf5"), ("黑色", "26272bf2b32afbfaf5fbfaf5")]),
        "rp_float_island" => (["外圈", "条纹"], [("青绿", "fbfaf54fb8c9f58aa8fbfaf5"), ("粉色", "fbfaf5f58aa8f58aa8fbfaf5"), ("黄色", "fbfaf5f2c838f58aa8fbfaf5"), ("黑色", "26272bd9b45af58aa8fbfaf5"), ("红色", "fbfaf5e8434af58aa8fbfaf5")]),
        "rp_sauna" => (["外壁", "内壁", "木凳", "铁箍"], [("雪松木", "a8743ec99a63d9b27c9aa0a6"), ("深色木", "4a3424a87a4cc99a639aa0a6"), ("松木", "d8b27ae0c090ecd4a88a8d94"), ("红木", "8a2f28c99a63d9b27c2a2b30"), ("炭黑", "26272ba87a4cc99a63c9a25a")]),
        "rp_log_seat" => (["木料"], [("松木", "c79a63c79a63c79a63c79a63"), ("橡木", "a8743ec79a63c79a63c79a63"), ("桦木", "e0ccaac79a63c79a63c79a63"), ("胡桃木", "6a4428c79a63c79a63c79a63")]),
        "rp_camp_chair" => (["椅布", "扶手", "金属架"], [("红色", "c8452f2f31365a5e64fbfaf5"), ("绿色", "3f6b4a2f31365a5e64fbfaf5"), ("蓝色", "2f5a8a2f31365a5e64fbfaf5"), ("黑色", "2a2b301c1d202a2b30fbfaf5"), ("粉色", "f07aa85a5e64c4c8ccfbfaf5")]),
        "rp_sun_lounger" => (["木架", "软垫", "枕头", "金属件"], [("柚木", "b98250f4f1ea3f9fb59aa0a6"), ("白色", "f1f1eef4f1ea2f4a7ac4c8cc"), ("深色", "4a3424d8ccb8b0242a9aa0a6"), ("粉色", "e8d0b0fff0f4f07aa8c4c8cc"), ("黑色", "26272b3a3d42d9b45a9aa0a6")]),
        "rp_parasol" => (["伞杆", "伞布", "底座", "间色条纹"], [("蓝色", "b982503f9fb56c7076f4f1ea"), ("红色", "b98250c8402f6c7076f4f1ea"), ("白色", "b98250f4f1ea6c7076f4f1ea"), ("粉色", "f1f1eef07aa8c4c8ccfff6f8"), ("黑色", "3a3d4226272b2a2b3026272b"), ("暖阳黄", "b98250f2c02a6c7076f58a3a")]),
        "rp_string_lights" => (["灯杆", "灯泡"], [("暖黄", "2f3136ffd5962f31362f3136"), ("冷白", "2f3136fff4e42f31362f3136"), ("粉色", "2f3136ff9ac82f31362f3136"), ("蓝色", "2f31369ac8ff2f31362f3136"), ("绿色", "2f3136a8ffb02f31362f3136"), ("红色", "2f3136ff7a6a2f31362f3136")]),
        "rp_dining_table" => (["木料", "椅垫", "餐巾"], [("橡木", "8a5a34b9433cf6f2eaf6f2ea"), ("胡桃木", "4f321f3f6b4af6f2eaf6f2ea"), ("松木", "c99a632f5a8af6f2eaf6f2ea"), ("白色", "eeebe4f0a0b8f6f2eaf6f2ea"), ("黑色", "26272bd9b45af6f2eaf6f2ea")]),
        "rp_dining_cloth" => (["木料", "椅垫", "餐巾", "桌布"], [("白色", "8a5a34b9433cf6f2eaf6f2ea"), ("红色", "5a3824e8dcc4f6f2eaa82a2e"), ("藏青", "c99a63e8dcc4d9b45a26365a"), ("粉色", "eeebe4fff6f8f07aa8f6c8d4"), ("绿色", "6a4428f6f2eae8dcc43f6b4a"), ("黑色", "26272bb0242ad9b45a2a2b30")]),
        _ => null,
    };
}

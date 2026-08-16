using System;
using System.Collections.Generic;
using System.IO;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;

namespace Ctxd.Server
{
    // ─────────────────────────────────────────────────────────────────────────
    //  The NUMBERS live on the server (owner mandate): generals/troops/tactics
    //  stats are loaded from Server/data/*.json into a sim BattleSetup. The Unity
    //  client never holds the source of truth for these numbers — only visuals.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One authored rule step in scenario.json (select → condition → act) → sim <see cref="RuleStep"/>.</summary>
    public sealed class RuleStepDto
    {
        // SELECT — which combatants + which groups
        public string Scope = "EnemyActive";   // EnemyActive | EnemyAll | AllySelf | AllyActive | AllyAll
        public string Rows = "FrontRow";       // FrontRow | FrontNRows | AllRows | RowIndex
        public int RowCount = 1;               // Rows == FrontNRows
        public int RowIndex = 0;               // Rows == RowIndex
        public List<string> TroopFilter;       // troop names to hit (e.g. ["ChienXa"]); non-empty → filter by troop
        public int MaxGroups = 0;              // 0 = unlimited

        // CONDITION — optional gate
        public string Condition = "Always";    // Always | TargetHpBelowPct | TargetHpAbovePct | ActorMoraleFull | TerrainIs | TargetTroopPresent | Chance
        public double CondValue = 0;           // pct / probability
        public string CondTerrain = "Plain";
        public string CondTroop = "CungBinh";

        // ACTION — what to do
        public string Action = "Damage";       // Damage | InstantKill | SetToHpPct | Confuse | Pushback | Heal | Buff
        public double PowerScale = 1.0;
        public string Dist = "EvenByHp";        // EvenByHp | FocusFrontFirst
        public double HpPct = 0.0;
        public int ConfuseTurns = 1;
        public int PushbackTroops = 0;
        public double HealScale = 1.0;

        public RuleStep ToStep()
        {
            int mask = 0; bool filter = false;
            if (TroopFilter != null && TroopFilter.Count > 0)
            {
                filter = true;
                foreach (var s in TroopFilter)
                    if (Enum.TryParse<TroopType>(s, true, out var tt)) mask |= 1 << (int)tt;
            }
            return new RuleStep
            {
                Select = new TargetSelect
                {
                    Scope = P(Scope, TargetScope.EnemyActive),
                    Rows = P(Rows, RowMode.FrontRow),
                    RowCount = RowCount, RowIndexValue = RowIndex,
                    FilterByTroop = filter, TroopMask = mask, MaxGroups = MaxGroups,
                },
                Condition = new RuleCondition
                {
                    Kind = P(Condition, ConditionKind.Always),
                    Value = CondValue, Terrain = P(CondTerrain, Terrain.Plain), Troop = P(CondTroop, TroopType.CungBinh),
                },
                Action = new RuleAction
                {
                    Kind = P(Action, ActionKind.Damage), PowerScale = PowerScale, Dist = P(Dist, Distribution.EvenByHp),
                    HpPct = HpPct, ConfuseTurns = ConfuseTurns, PushbackTroops = PushbackTroops, HealScale = HealScale,
                },
            };
        }

        private static T P<T>(string s, T fallback) where T : struct => Enum.TryParse<T>(s, true, out var v) ? v : fallback;
    }

    public sealed class TacticDto
    {
        public string Id, Name, Kind = "Damage";
        public int RowsHit = 1;
        public double Power = 1.0;
        public bool IsAwakening;
        public double FixedPower;
        public int ConfusionTurns = 1;
        public int PushbackTroops;
        // [2A] chuỗi / không-né / Loạn Vũ
        public string NextTacticId;
        public bool Undodgeable, GrantsLuanwu;
        // [2C] biến thể địa hình
        public string TerrainTag;
        public double JiachengMult = 1.0;

        /// <summary>Rule-engine program (data-driven targeting). Non-empty → Kind becomes Rule and legacy Kind is ignored.</summary>
        public List<RuleStepDto> Program;

        public TacticSpec ToSpec()
        {
            bool hasProgram = Program != null && Program.Count > 0;
            var spec = new TacticSpec
            {
                Id = Id, DisplayName = string.IsNullOrEmpty(Name) ? Id : Name,
                Kind = hasProgram ? TacticEffectKind.Rule : ParseEnum(Kind, TacticEffectKind.Damage),
                RowsHit = RowsHit, Power = Power, IsAwakening = IsAwakening,
                FixedPower = FixedPower, ConfusionTurns = ConfusionTurns, PushbackTroops = PushbackTroops,
            };
            if (hasProgram)
            {
                spec.Program = new TacticProgram();
                foreach (var s in Program) if (s != null) spec.Program.Steps.Add(s.ToStep());
            }
            spec.NextTacticId = NextTacticId;
            spec.Undodgeable = Undodgeable;
            spec.GrantsLuanwu = GrantsLuanwu;
            spec.JiachengMult = JiachengMult;
            if (!string.IsNullOrEmpty(TerrainTag) && Enum.TryParse<Terrain>(TerrainTag, true, out var tt)) spec.TerrainTag = tt;
            return spec;
        }

        private static T ParseEnum<T>(string s, T fallback) where T : struct
            => Enum.TryParse<T>(s, true, out var v) ? v : fallback;
    }

    public sealed class GeneralDto
    {
        public string Id, DisplayName, Troop = "ThuongBinh";
        public double NormalAtk = 500, NormalDef = 280, TacticAtk = 480, TacticDef = 260, Strategy = 75, Resilience = 0.1;
        public int TroopCapacity = 3800;
        public int Rows = 4;
        public int Level = 100;   // cấp tướng (display only — the picker shows it)
        public bool FiveStar, CanAwaken, StartAwakened;
        public TacticDto Skill1, Skill2;

        /// <summary>Optional per-group troop-type layout (rows × groups). Absent → uniform Rows×GroupsPerRow of the general's Troop.</summary>
        public List<List<string>> Formation;

        /// <summary>Trỏ tới một Id trong data/formations.json. Khai trường này thì Formation/Rows/RowShape
        /// bị bỏ qua — thư viện quyết cả số hàng lẫn chỗ đứng.</summary>
        public string FormationId;

        // ── Cách VẼ đơn vị (không đụng tới cách nó đánh). Bỏ trống = lính thường. ────────────────────
        /// <summary>Số NHÓM mỗi hàng. 0 = 3 (mặc định). Đặt 1 cho tướng đơn (boss / đấu tay đôi).</summary>
        public int GroupsPerRow;
        /// <summary>Số SPRITE mỗi nhóm (cột × hàng). 0 = 3 × 2 = 6. Đặt 1 và 1 cho đúng MỘT hình.</summary>
        public int SpriteCols, SpriteRows;
        /// <summary>Hệ số phóng to, NHÂN lên unitScale chung của sân. 0 = 1× (cỡ lính thường).</summary>
        public double UnitScale;
        /// <summary>Chỉ định art cụ thể theo <c>UnitVisualDefinition.unitId</c> (vd "102"). Bỏ trống = art theo binh chủng.</summary>
        public string VisualId;

        // ── [G2] Dáng hàng: "CanhCung" → hàng ĐANG giao tranh cong hình cánh cung (client uốn rowSlot 0). ──
        /// <summary>"HangNgang" (mặc định) | "CanhCung". Hàng sau thẳng; tiến lên hàng đầu mới cong.</summary>
        public string RowShape;
        /// <summary>Dáng RIÊNG từng hàng theo index, vd ["HangNgang","HangNgang","CanhTrai","CanhPhai"] —
        /// 2 hàng cuối đứng làm CÁNH 2 bên và luôn giao tranh. Đè RowShape chung.</summary>
        public List<string> RowShapes;
        /// <summary>[G1] Số hàng TRƯỚC được diễn animation đánh. 0 = mặc định 1 (chỉ hàng đầu). Vd 2 = cung binh hàng 2 cùng bắn.</summary>
        public int EngageRows;

        // ── [F] Gãy giáp: nhóm dưới LowHpPct máu đổi sang art này (server tự đổi, client swap tại chỗ). ──
        /// <summary>Art khi tổn thương (UnitVisualDefinition.unitId). Bỏ trống = không đổi hình.</summary>
        public string LowHpVisualId;
        /// <summary>Ngưỡng máu đổi hình. 0 = 0.5 (dưới 50%).</summary>
        public double LowHpPct;

        // ── Package D: nhóm GIỮA hàng CUỐI thành 1 hình lớn (số lượng 1 SPRITE, +30%) ──
        /// <summary>true → nhóm giữa (floor(n/2)) của HÀNG CUỐI thành 1 hình lớn. Bỏ trống = không đổi.</summary>
        public bool LastRowMiddleSingle;
        /// <summary>Art "B" cho hình giữa hàng cuối (UnitVisualDefinition.unitId). Bỏ trống = giữ art nhóm.</summary>
        public string LastRowMiddleVisualId;
        /// <summary>Hệ số phóng to hình giữa hàng cuối. 0 = 1.3 (mặc định, +30%).</summary>
        public double LastRowMiddleScale;

        /// <summary>Gom các khoá VẼ thành style, hoặc null nếu không khai khoá nào (tướng cũ giữ nguyên hình).</summary>
        public GroupStyle ToStyle()
            => (GroupsPerRow > 0 || SpriteCols > 0 || SpriteRows > 0 || UnitScale > 0 || !string.IsNullOrEmpty(VisualId)
                || LastRowMiddleSingle || !string.IsNullOrEmpty(RowShape) || (RowShapes != null && RowShapes.Count > 0)
                || !string.IsNullOrEmpty(LowHpVisualId))
                ? new GroupStyle
                {
                    GroupsPerRow = GroupsPerRow, SpriteCols = SpriteCols, SpriteRows = SpriteRows,
                    Scale = (float)UnitScale, VisualId = VisualId,
                    LastRowMiddleSingle = LastRowMiddleSingle,
                    LastRowMiddleVisualId = LastRowMiddleVisualId,
                    LastRowMiddleScale = (float)LastRowMiddleScale,
                    RowShape = Enum.TryParse<RowShape>(RowShape, true, out var rs) ? rs : Battle.Sim.RowShape.HangNgang,
                    RowShapes = ParseRowShapes(RowShapes),
                    LowHpVisualId = LowHpVisualId, LowHpPct = (float)LowHpPct,
                }
                : null;

        private static RowShape[] ParseRowShapes(List<string> src)
        {
            if (src == null || src.Count == 0) return null;
            var arr = new RowShape[src.Count];
            for (int i = 0; i < src.Count; i++)
                arr[i] = Enum.TryParse<RowShape>(src[i], true, out var v) ? v : Battle.Sim.RowShape.HangNgang;
            return arr;
        }

        /// <summary>Optional deputy general (phó tướng): takes ONE row of this general — own stats, HP = total/rows.</summary>
        public GeneralDto Deputy;

        /// <summary>Optional thiên phú % Lực chiến (战力) theo địa hình (RE): {"City":0.25,"Plain":0.20}.
        /// City (Thành trì) chỉ áp phe Công. Giá trị % là DATA server (RE không lộ số → tunable).</summary>
        public Dictionary<string, double> TerrainBonus;

        /// <summary>[2B] Optional khắc chế binh chủng per-tướng (Thức tỉnh/tech): {"CungBinh":0.15}. Cộng chồng lên ring.</summary>
        public Dictionary<string, double> CounterVsTroop;

        /// <summary>[2C] Optional biến thể chiến pháp theo địa hình (mỗi cái có TerrainTag + JiachengMult).</summary>
        public List<TacticDto> Skill2Variants;

        public Combatant ToCombatant(Faction faction, string runtimeId, FormationLibrary lib = null)
        {
            var skill2 = Skill2?.ToSpec();
            var troop = Enum.TryParse<TroopType>(Troop, true, out var t) ? t : TroopType.ThuongBinh;
            int cap = Math.Max(1, TroopCapacity);
            var c = new Combatant
            {
                Id = runtimeId,
                DefId = Id,
                DisplayName = string.IsNullOrEmpty(DisplayName) ? Id : DisplayName,
                Faction = faction,
                Troop = troop,
                Stats = new GeneralStats(NormalAtk, NormalDef, TacticAtk, TacticDef, Strategy, Resilience),
                MaxTroops = cap,
                Troops = cap,
                Rows = Rows,
                FiveStar = FiveStar,
                Skill1 = Skill1?.ToSpec(),
                Skill2 = skill2,
                Awakened = StartAwakened || (CanAwaken && skill2 != null && skill2.IsAwakening),
                Style = ToStyle(),
                EngageRows = EngageRows,   // [G1]
            };

            // ── Đường DATA-DRIVEN: đội hình lấy từ thư viện. Thắng mọi khai báo cũ. ──
            // DỰNG TRƯỚC rồi mới cam kết. Đội hình có "Cells": [] (người config tạo đội hình mới rất hay
            // bắt đầu như vậy) dựng ra 0 hàng → BattleRunner.BuildSide lại dựng khối vuông uniform. Nếu lúc
            // đó đã trót gán FormationId và nhân hệ số thưởng thì tướng ăn thưởng của đội hình nó KHÔNG
            // HỀ đứng, còn gói tin thì mang nhãn một đội hình không được vẽ ra — im lặng tuyệt đối.
            var spec = lib?.Get(FormationId);
            if (spec != null)
            {
                var built = FormationBuilder.FromCells(spec, cap, troop, c.Style);
                if (built.Count > 0)
                {
                    c.FormationId = spec.Id;
                    c.Formation.AddRange(built);
                    c.SyncTroops();
                    c.Rows = c.Formation.Count;   // đội hình quyết số hàng, KHÔNG phải Rows khai tay
                    ApplyFormationBonus(c, spec);
                    return FinishCombatant(c);
                }
                Console.WriteLine($"[server] cảnh báo: đội hình '{spec.Id}' KHÔNG có ô nào (Cells rỗng) — tướng " +
                                  $"'{Id}' rơi về đường cũ: không nhận nhãn FormationId, không ăn hệ số thưởng.");
            }
            // Chỉ kêu "không có trong thư viện" khi THẬT SỰ có thư viện để tra: nơi gọi cố tình không truyền
            // thư viện (phó tướng — xem AddWithDeputy) đã tự in cảnh báo đúng lý do của nó rồi.
            else if (lib != null && !string.IsNullOrEmpty(FormationId))
                Console.WriteLine($"[server] cảnh báo: tướng '{Id}' trỏ FormationId '{FormationId}' không có trong thư viện — dùng đường cũ.");

            if (Formation != null && Formation.Count > 0)
            {
                var layout = new List<List<TroopType>>();
                foreach (var row in Formation)
                {
                    var rl = new List<TroopType>();
                    if (row != null)
                        foreach (var s in row)
                            rl.Add(Enum.TryParse<TroopType>(s, true, out var gt) ? gt : troop);
                    layout.Add(rl);
                }
                c.Formation.AddRange(FormationBuilder.FromLayout(layout, cap, c.Style));
                c.SyncTroops();
                // Rows is authored separately and is easy to forget; several systems read it as the row count
                // (InstantTo1Hp scales by it, the HUD ships it). Trust the layout — but only if it produced rows,
                // because a layout of empty rows yields none and would leave Rows = 0.
                if (c.Formation.Count > 0) c.Rows = c.Formation.Count;
            }
            // else: BattleRunner.BuildSide builds a uniform Rows×GroupsPerRow formation of `troop`.

            return FinishCombatant(c);
        }

        /// <summary>Phần đuôi dùng chung cho cả đường thư viện lẫn đường cũ.</summary>
        private Combatant FinishCombatant(Combatant c)
        {
            if (TerrainBonus != null && TerrainBonus.Count > 0)
            {
                c.TerrainBonus = new Dictionary<int, double>();
                foreach (var kv in TerrainBonus)
                    if (Enum.TryParse<Terrain>(kv.Key, true, out var ter)) c.TerrainBonus[(int)ter] = kv.Value;
                    else Console.WriteLine($"[server] cảnh báo: TerrainBonus của '{Id}' có địa hình '{kv.Key}' không hợp lệ — bỏ qua.");
            }

            if (CounterVsTroop != null && CounterVsTroop.Count > 0)
            {
                c.CounterVsTroop = new Dictionary<int, double>();
                foreach (var kv in CounterVsTroop)
                    if (Enum.TryParse<TroopType>(kv.Key, true, out var tt)) c.CounterVsTroop[(int)tt] = kv.Value;
                    else Console.WriteLine($"[server] cảnh báo: CounterVsTroop của '{Id}' có binh chủng '{kv.Key}' không hợp lệ — bỏ qua.");
            }

            if (Skill2Variants != null && Skill2Variants.Count > 0)
            {
                c.Skill2Variants = new List<TacticSpec>();
                foreach (var sv in Skill2Variants) if (sv != null) c.Skill2Variants.Add(sv.ToSpec());
            }
            return c;
        }

        /// <summary>Hệ số thưởng chỉ số của đội hình. Nhân lên chỉ số GỐC, trước mọi hệ số khác.
        /// Hệ số &lt;= 0 coi như KHÔNG KHAI (dùng 1.0) — theo đúng quy ước "0 = mặc định" của cả lược
        /// đồ; nếu không, gõ 0 với ý "không thưởng" sẽ xoá sạch chỉ số của tướng.</summary>
        private static void ApplyFormationBonus(Combatant c, FormationSpec spec)
        {
            if (spec == null) return;
            var s = c.Stats;
            s.NormalAtk *= Mult(spec.NormalAtkMult, spec.Id, "NormalAtkMult");
            s.NormalDef *= Mult(spec.NormalDefMult, spec.Id, "NormalDefMult");
            s.TacticAtk *= Mult(spec.TacticAtkMult, spec.Id, "TacticAtkMult");
            s.TacticDef *= Mult(spec.TacticDefMult, spec.Id, "TacticDefMult");
            c.Stats = s;   // GeneralStats là struct — phải gán lại
        }

        private static float Mult(float v, string formationId, string field)
        {
            if (v > 0f) return v;
            Console.WriteLine($"[server] cảnh báo: đội hình '{formationId}' có {field} = {v} (<= 0) — coi như không khai, dùng 1.0.");
            return 1f;
        }

        /// <summary>Composite "Lực chiến (战力)" — a display-only power stat (NOT damage). Server-owned formula.</summary>
        public int Power()
            => (int)(TroopCapacity * 2 + (NormalAtk + NormalDef + TacticAtk + TacticDef) * 20 + Strategy * 50
                     + (FiveStar ? 30000 : 0));

        /// <summary>Project to the wire summary shown in the "Chọn tướng" picker.</summary>
        public GeneralSummary ToSummary()
            => new GeneralSummary
            {
                Id = Id,
                DisplayName = string.IsNullOrEmpty(DisplayName) ? Id : DisplayName,
                Troop = Enum.TryParse<TroopType>(Troop, true, out var t) ? t : TroopType.ThuongBinh,
                Power = Power(),
                Level = Level,
                Rows = Rows,
                Skill2Name = Skill2?.Name ?? Skill1?.Name,
            };
    }

    public sealed class ScenarioDto
    {
        public string Terrain = "Plain";
        public ulong Seed = 20260630;
        public string OffenseNation = "Thục", DefenseNation = "Ngụy";
        public bool EnableCityTower;   // [2E] bật trụ tên (chỉ có tác dụng khi Terrain=City)
        public double AdvanceClashPct; // [E] % quân hàng vừa tiến lên chịu "va nhẹ" khi đổi hàng (0 = tắt — mặc định, 0-drift)
        public List<GeneralDto> Offense = new List<GeneralDto>();
        public List<GeneralDto> Defense = new List<GeneralDto>();
        public List<GeneralDto> OffenseReserve = new List<GeneralDto>();   // 借兵 pool (strongest added on Mượn Binh)
        public List<GeneralDto> DefenseReserve = new List<GeneralDto>();

        public BattleSetup ToSetup(FormationLibrary lib = null)
        {
            var setup = new BattleSetup
            {
                Terrain = Enum.TryParse<Terrain>(Terrain, true, out var ter) ? ter : Battle.Sim.Terrain.Plain,
                Seed = Seed,
                OffenseNation = OffenseNation,
                DefenseNation = DefenseNation,
                Config = new BattleConfig(),
            };
            setup.Config.EnableCityTower = EnableCityTower;   // [2E]
            if (AdvanceClashPct > 0) setup.Config.AdvanceClashPct = AdvanceClashPct;   // [E] va chạm đổi hàng per-màn
            for (int i = 0; i < Offense.Count; i++) AddWithDeputy(setup.OffenseLineup, Offense[i], Faction.Offense, "off", i, lib);
            for (int i = 0; i < Defense.Count; i++) AddWithDeputy(setup.DefenseLineup, Defense[i], Faction.Defense, "def", i, lib);
            if (OffenseReserve != null)
                for (int i = 0; i < OffenseReserve.Count; i++) setup.OffenseReserve.Add(OffenseReserve[i].ToCombatant(Faction.Offense, $"offres_{i}_{OffenseReserve[i].Id}", lib));
            if (DefenseReserve != null)
                for (int i = 0; i < DefenseReserve.Count; i++) setup.DefenseReserve.Add(DefenseReserve[i].ToCombatant(Faction.Defense, $"defres_{i}_{DefenseReserve[i].Id}", lib));
            return setup;
        }

        // A general optionally brings a deputy (phó tướng) that takes ONE of its rows.
        static void AddWithDeputy(List<Combatant> dst, GeneralDto g, Faction f, string pfx, int i, FormationLibrary lib)
        {
            var main = g.ToCombatant(f, $"{pfx}_{i}_{g.Id}", lib);

            // Đội hình thư viện THẮNG phó tướng: tách phó tướng sẽ dựng lại uniform và xoá sạch
            // hình học của thư viện, trong khi FormationId vẫn còn -> gói tin nói dối. Thà bỏ phó
            // tướng và nói to, còn hơn âm thầm vẽ sai đội hình mà người config vừa xếp.
            if (g.Deputy != null && !string.IsNullOrEmpty(main.FormationId))
                Console.WriteLine($"[server] cảnh báo: tướng '{g.Id}' khai cả FormationId '{main.FormationId}' lẫn Deputy — BỎ QUA phó tướng để giữ đội hình.");

            if (g.Deputy != null && main.Rows > 1 && string.IsNullOrEmpty(main.FormationId))
            {
                int perRow = Math.Max(1, main.MaxTroops / main.Rows);
                int mainRows = main.Rows - 1;
                main.Rows = mainRows; main.MaxTroops = perRow * mainRows; main.Troops = main.MaxTroops;
                main.Formation.Clear();
                main.Formation.AddRange(FormationBuilder.Uniform(mainRows, FormationBuilder.DefaultGroupsPerRow, main.Troop, main.MaxTroops, main.Style));
                main.SyncTroops();
                dst.Add(main);

                // Phó tướng LUÔN bị dựng lại thành ĐÚNG 1 hàng uniform ở ngay dưới đây, nên truyền thư viện
                // cho nó chỉ tổ hại: hình học bị xoá trắng mà nhãn FormationId vẫn nằm trên gói tin và hệ số
                // thưởng thì đã ăn. KHÔNG truyền lib → phó tướng chắc chắn không nhãn, không thưởng, đúng
                // hình được vẽ. Nói to lý do, đừng bỏ qua trong im lặng.
                if (!string.IsNullOrEmpty(g.Deputy.FormationId))
                    Console.WriteLine($"[server] cảnh báo: phó tướng '{g.Deputy.Id}' của '{g.Id}' khai FormationId " +
                                      $"'{g.Deputy.FormationId}' — BỎ QUA: phó tướng luôn dựng lại thành 1 hàng, " +
                                      $"nên không nhận nhãn cũng không ăn hệ số thưởng.");
                var dep = g.Deputy.ToCombatant(f, $"{pfx}_{i}_{g.Id}_dep", null);
                dep.DisplayName = (string.IsNullOrEmpty(g.Deputy.DisplayName) ? g.Deputy.Id : g.Deputy.DisplayName) + " (Phó)";
                dep.Rows = 1; dep.MaxTroops = perRow; dep.Troops = perRow;
                dep.Formation.Clear();
                dep.Formation.AddRange(FormationBuilder.Uniform(1, FormationBuilder.DefaultGroupsPerRow, dep.Troop, perRow, dep.Style));
                dep.SyncTroops();
                dst.Add(dep);
            }
            else dst.Add(main);
        }

        // ── campaign flow: difficulty scaling + roster-chosen offense ─────────────

        /// <summary>Multiplier applied to enemy (Defense) troop capacity per difficulty tier
        /// 1..5 = 简单/普通/困难/地狱/战神 (Dễ/Thường/Khó/Địa Ngục/Chiến Thần). 0/1 → no scaling.</summary>
        public static double DifficultyMultiplier(int tier) => tier switch
        {
            <= 1 => 1.0,   // Dễ + Thường không tăng địch (Dễ có thể yếu hơn nếu muốn, giữ 1.0 cho an toàn)
            2 => 1.0,
            3 => 1.6,
            4 => 2.4,
            5 => 3.5,
            _ => 1.0,
        };

        /// <summary>Scale the defending army's troop capacity by the difficulty tier (server-authoritative).</summary>
        public void ApplyDifficulty(int tier)
        {
            double m = DifficultyMultiplier(tier);
            if (m == 1.0 || Defense == null) return;
            foreach (var g in Defense)
            {
                if (g == null) continue;
                g.TroopCapacity = Math.Max(1, (int)Math.Round(g.TroopCapacity * m));
                if (g.Deputy != null) g.Deputy.TroopCapacity = Math.Max(1, (int)Math.Round(g.Deputy.TroopCapacity * m));
            }
        }

        /// <summary>Replace the stage's default offense with the roster generals the player chose (in slot order).
        /// Unknown ids are skipped; if nothing resolves, the stage's own Offense is kept.</summary>
        public void OverrideOffense(IList<string> chosenIds, IList<GeneralDto> roster)
        {
            if (chosenIds == null || chosenIds.Count == 0 || roster == null || roster.Count == 0) return;
            var byId = new Dictionary<string, GeneralDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in roster) if (g != null && !string.IsNullOrEmpty(g.Id) && !byId.ContainsKey(g.Id)) byId[g.Id] = g;
            var picked = new List<GeneralDto>();
            foreach (var id in chosenIds)
                if (!string.IsNullOrEmpty(id) && byId.TryGetValue(id, out var g)) picked.Add(g);
            if (picked.Count > 0) Offense = picked;
        }
    }

    /// <summary>roster.json → the pool of generals the player can pick from ("Chọn tướng").</summary>
    public sealed class RosterDto
    {
        public List<GeneralDto> Generals = new List<GeneralDto>();
    }

    /// <summary>stages.json → the campaign stage catalog ("Chọn màn"). Each entry's Id maps to a {Id}.json scenario.</summary>
    public sealed class StagesManifestDto
    {
        public List<StageInfo> Stages = new List<StageInfo>();
    }

    public static class ScenarioLoader
    {
        public static ScenarioDto Load(string scenarioId = null)
        {
            string dir = ResolveDataDir();
            string file = string.IsNullOrEmpty(scenarioId) ? "scenario.json" : $"{scenarioId}.json";
            string path = Path.Combine(dir, file);
            if (!File.Exists(path))
            {
                Console.WriteLine($"[server] scenario '{path}' not found — using a built-in default.");
                return Default();
            }
            var dto = Wire.Deserialize<ScenarioDto>(File.ReadAllText(path));
            Console.WriteLine($"[server] loaded scenario '{path}': {dto.Offense.Count} vs {dto.Defense.Count}, terrain {dto.Terrain}.");
            return dto;
        }

        // ── campaign catalog: roster ("Chọn tướng") + stages ("Chọn màn") ─────────

        /// <summary>The full pickable roster (raw DTOs) from data/roster.json. Empty list if the file is absent.</summary>
        public static List<GeneralDto> LoadRosterDtos()
        {
            string path = Path.Combine(ResolveDataDir(), "roster.json");
            if (!File.Exists(path))
            {
                Console.WriteLine($"[server] roster '{path}' not found — using a built-in default roster.");
                return DefaultRoster();
            }
            var dto = Wire.Deserialize<RosterDto>(File.ReadAllText(path));
            return dto?.Generals ?? new List<GeneralDto>();
        }

        /// <summary>Roster projected to wire summaries for the picker UI.</summary>
        public static List<GeneralSummary> RosterSummaries()
        {
            var list = new List<GeneralSummary>();
            foreach (var g in LoadRosterDtos()) if (g != null) list.Add(g.ToSummary());
            return list;
        }

        /// <summary>The campaign stage catalog from data/stages.json. Empty list if the file is absent.</summary>
        public static List<StageInfo> ListStages()
        {
            string path = Path.Combine(ResolveDataDir(), "stages.json");
            if (!File.Exists(path))
            {
                Console.WriteLine($"[server] stages '{path}' not found — using a built-in default stage list.");
                return DefaultStages();
            }
            var dto = Wire.Deserialize<StagesManifestDto>(File.ReadAllText(path));
            return dto?.Stages ?? new List<StageInfo>();
        }

        /// <summary>Thư viện đội hình từ data/formations.json. Đọc mới mỗi lần gọi (không cache)
        /// nên sửa file xong là trận SAU ăn ngay.
        /// <para>Cảnh báo phải được IN RA: gõ sai binh chủng (vd "BoBinh" — TroopType không có giá trị này,
        /// bộ binh là "ThuongBinh") mà nuốt mất thì người config chỉ thấy quân hiện sai binh chủng, không
        /// có manh mối nào. FormationLoader gom lời cảnh báo, chỗ này là nơi duy nhất biết Console.</para></summary>
        public static FormationLibrary LoadFormations()
        {
            var warnings = new List<string>();
            var lib = FormationLoader.Load(ResolveDataDir(), warnings);
            foreach (var w in warnings) Console.WriteLine($"[server] cảnh báo: {w}");
            return lib;
        }

        /// <summary>data/ next to the exe (copied), else walk up to find Server/data.</summary>
        public static string ResolveDataDir()
        {
            string near = Path.Combine(AppContext.BaseDirectory, "data");
            if (Directory.Exists(near)) return near;
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && d != null; i++, d = d.Parent)
            {
                string candidate = Path.Combine(d.FullName, "data");
                if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "scenario.json"))) return candidate;
                candidate = Path.Combine(d.FullName, "Server", "data");
                if (Directory.Exists(candidate)) return candidate;
            }
            return near;
        }

        private static ScenarioDto Default()
        {
            ScenarioDto s = new ScenarioDto();
            s.Offense.Add(new GeneralDto { Id = "guanyu", DisplayName = "Quan Vũ", Troop = "KyBinh", TroopCapacity = 16043, FiveStar = true, CanAwaken = true, NormalAtk = 640, TacticAtk = 600, Skill2 = new TacticDto { Id = "wushen", Name = "Võ Thần Phụ Thể", Kind = "AoeDamage", RowsHit = 3, Power = 1.9, IsAwakening = true, FixedPower = 2.6 } });
            s.Defense.Add(new GeneralDto { Id = "caocao", DisplayName = "Tào Tháo", Troop = "KyBinh", TroopCapacity = 13770, NormalAtk = 560, TacticAtk = 540, Skill2 = new TacticDto { Id = "rampage", Name = "Loạn Thế Gian Hùng", Kind = "Damage", RowsHit = 2, Power = 1.6 } });
            return s;
        }

        private static List<GeneralDto> DefaultRoster()
        {
            // Minimal safety-net roster (used only if data/roster.json is missing).
            return new List<GeneralDto>
            {
                new GeneralDto { Id = "guanyu", DisplayName = "Quan Vũ", Troop = "KyBinh", Level = 220, TroopCapacity = 16043, FiveStar = true, CanAwaken = true, NormalAtk = 640, NormalDef = 320, TacticAtk = 600, TacticDef = 300, Strategy = 92, Skill2 = new TacticDto { Id = "wushen", Name = "Võ Thần Phụ Thể", Kind = "AoeDamage", RowsHit = 3, Power = 1.9, IsAwakening = true, FixedPower = 2.6 } },
                new GeneralDto { Id = "zhaoyun", DisplayName = "Triệu Vân", Troop = "KyBinh", Level = 200, TroopCapacity = 11497, CanAwaken = true, NormalAtk = 610, NormalDef = 330, TacticAtk = 580, TacticDef = 300, Strategy = 85, Skill2 = new TacticDto { Id = "dragonspear", Name = "Long Thương Ngạo Thế", Kind = "AoeDamage", RowsHit = 4, Power = 1.7 } },
                new GeneralDto { Id = "zhangfei", DisplayName = "Trương Phi", Troop = "ThuongBinh", Level = 190, TroopCapacity = 13770, CanAwaken = true, NormalAtk = 600, NormalDef = 360, TacticAtk = 540, TacticDef = 320, Strategy = 70, Skill2 = new TacticDto { Id = "roar", Name = "Diệt Thế Bào Hao", Kind = "Pushback", RowsHit = 3, Power = 1.6, PushbackTroops = 800 } },
                new GeneralDto { Id = "huangzhong", DisplayName = "Hoàng Trung", Troop = "CungBinh", Level = 170, TroopCapacity = 9930, NormalAtk = 590, TacticAtk = 600, Strategy = 68, Skill1 = new TacticDto { Id = "volley", Name = "Liên Châu Tiễn", Kind = "AoeDamage", RowsHit = 2, Power = 1.2 } },
            };
        }

        private static List<StageInfo> DefaultStages()
        {
            return new List<StageInfo>
            {
                new StageInfo { Id = "stage_khanhvang", Name = "Trấn Áp Khăn Vàng", Terrain = "Plain",  DefenseNation = "Khăn Vàng", Desc = "184 — Khởi nghĩa Hoàng Cân.", EnemyCount = 3 },
                new StageInfo { Id = "stage_quando",    Name = "Đại Chiến Quan Độ", Terrain = "Pass",   DefenseNation = "Viên Thiệu", Desc = "200 — Tào vs Viên.",       EnemyCount = 4 },
                new StageInfo { Id = "stage_xichbich",  Name = "Xích Bích Hỏa Công", Terrain = "Water", DefenseNation = "Tào Ngụy",  Desc = "208 — Liên minh Tôn-Lưu.", EnemyCount = 5 },
            };
        }
    }
}

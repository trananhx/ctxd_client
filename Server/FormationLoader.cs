using System;
using System.Collections.Generic;
using System.IO;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;

namespace Ctxd.Server
{
    /// <summary>Một ô trong formations.json. Tên trường = tên khoá JSON (PascalCase), theo đúng lối các DTO khác.</summary>
    public sealed class FormationCellDto
    {
        public float X, Y;
        public float? EX, EY;
        public int Row;
        public bool Neo;
        public string Troop;
        public string VisualId;
        public float Scale;
        public int SpriteCols, SpriteRows;
        public float Weight;

        public FormationCell ToCell(string formationId, List<string> warnings)
        {
            TroopType? troop = null;
            if (!string.IsNullOrEmpty(Troop))
            {
                if (Enum.TryParse<TroopType>(Troop, true, out var t)) troop = t;
                else warnings?.Add($"đội hình '{formationId}': binh chủng '{Troop}' không hợp lệ — dùng binh chủng của tướng.");
            }
            return new FormationCell
            {
                X = X, Y = Y, Ex = EX, Ey = EY, Row = Row, Neo = Neo,
                Troop = troop, VisualId = VisualId, Scale = Scale,
                SpriteCols = SpriteCols, SpriteRows = SpriteRows, Weight = Weight,
            };
        }
    }

    public sealed class FormationDto
    {
        public string Id, Name, Desc;
        public double NormalAtkMult = 1, NormalDefMult = 1, TacticAtkMult = 1, TacticDefMult = 1;
        public List<string> FavouredTroops;
        public List<FormationCellDto> Cells = new List<FormationCellDto>();

        public FormationSpec ToSpec(List<string> warnings)
        {
            var spec = new FormationSpec
            {
                Id = Id, Name = string.IsNullOrEmpty(Name) ? Id : Name, Desc = Desc,
                NormalAtkMult = (float)NormalAtkMult, NormalDefMult = (float)NormalDefMult,
                TacticAtkMult = (float)TacticAtkMult, TacticDefMult = (float)TacticDefMult,
            };
            if (FavouredTroops != null)
            {
                spec.FavouredTroops = new List<TroopType>();
                foreach (var s in FavouredTroops)
                    if (Enum.TryParse<TroopType>(s, true, out var t)) spec.FavouredTroops.Add(t);
                    else warnings?.Add($"đội hình '{Id}': FavouredTroops có '{s}' không hợp lệ — bỏ qua.");
            }
            if (Cells != null)
                foreach (var c in Cells) if (c != null) spec.Cells.Add(c.ToCell(Id, warnings));
            return spec;
        }
    }

    public sealed class FormationLibraryDto
    {
        public List<FormationDto> Formations = new List<FormationDto>();
    }

    /// <summary>Đọc thư viện đội hình từ data/formations.json. KHÔNG cache — sửa file xong,
    /// trận SAU là ăn ngay, không phải khởi động lại server.</summary>
    public static class FormationLoader
    {
        public const string FileName = "formations.json";

        /// <summary>Thiếu file → thư viện rỗng (mọi tướng đi đường cũ). Không bao giờ ném lỗi.</summary>
        public static FormationLibrary Load(string dir, List<string> warnings = null)
        {
            var lib = new FormationLibrary();
            if (string.IsNullOrEmpty(dir)) return lib;
            string path = Path.Combine(dir, FileName);
            if (!File.Exists(path)) return lib;

            FormationLibraryDto dto;
            try { dto = Wire.Deserialize<FormationLibraryDto>(File.ReadAllText(path)); }
            catch (Exception e)
            {
                Console.WriteLine($"[server] '{path}' hỏng — bỏ qua thư viện đội hình: {e.Message}");
                return lib;
            }
            if (dto?.Formations == null) return lib;
            foreach (var f in dto.Formations) if (f != null) lib.Add(f.ToSpec(warnings));
            Console.WriteLine($"[server] nạp {lib.Count} đội hình từ '{path}'.");
            return lib;
        }
    }
}

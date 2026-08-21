using System;
using System.Collections.Generic;

namespace Ctxd.Battle.Sim
{
    /// <summary>
    /// Một Ô trong đội hình — vừa là MỘT TÚI MÁU (dựng ra <see cref="Group"/>), vừa là chỗ đứng của nó.
    /// <para><see cref="X"/>/<see cref="Y"/> là ĐỘ LỆCH so với vạch hàng, KHÔNG phải toạ độ tuyệt đối:
    /// nhờ vậy hàng sau vẫn DỒN LÊN khi hàng trước chết (client tính vạch hàng theo slot hàng còn sống).
    /// <see cref="Ex"/>/<see cref="Ey"/> là chỗ đứng khi GIÁP LÁ CÀ; null = đứng yên khi giao tranh.</para>
    /// </summary>
    public sealed class FormationCell
    {
        /// <summary>Lệch NGANG. Đơn vị = 1 khoảng cách nhóm (groupSpacing của sân).</summary>
        public float X;
        /// <summary>Lệch NÔNG/SÂU so với vạch hàng. Âm = nhô về phía địch.</summary>
        public float Y;
        /// <summary>Chỗ đứng khi hàng này đang giao tranh. null = giữ nguyên X/Y.</summary>
        public float? Ex, Ey;

        /// <summary>Hàng LOGIC — chỉ dùng cho luật đánh (hàng 0 chịu đòn trước). KHÔNG quy định chỗ đứng.</summary>
        public int Row;

        /// <summary>true → X/Y là toạ độ TUYỆT ĐỐI, ô không chiếm slot chiều sâu và luôn ở thế giao tranh.
        /// Đây là cách tái hiện hàng CÁNH trái/phải mà không cần enum.</summary>
        public bool Neo;

        /// <summary>null = dùng binh chủng của tướng.</summary>
        public TroopType? Troop;
        /// <summary>null = art theo binh chủng (UnitVisualDefinition.unitId, vd "43").</summary>
        public string VisualId;
        /// <summary>0 = 1× (nhân lên unitScale của sân).</summary>
        public float Scale;
        /// <summary>0 = mặc định 3×2 = 6 sprite.</summary>
        public int SpriteCols, SpriteRows;
        /// <summary>Tỉ trọng chia binh lực. 0 = 1. Cả đội hình đều bỏ trống → chia ĐỀU (giống hành vi cũ).</summary>
        public float Weight;
    }

    /// <summary>
    /// Một đội hình trong thư viện. SỐ Ô LÀ CỐ ĐỊNH — mỗi ô là một túi máu, nên "thế chiến" chỉ
    /// đổi được CHỖ ĐỨNG (Ex/Ey), không đẻ thêm/gộp bớt ô giữa trận.
    /// </summary>
    public sealed class FormationSpec
    {
        public string Id, Name, Desc;

        /// <summary>Hệ số nhân chỉ số khi dùng đội hình này. 1 = không thưởng.</summary>
        public float NormalAtkMult = 1f, NormalDefMult = 1f, TacticAtkMult = 1f, TacticDefMult = 1f;

        /// <summary>Binh chủng hợp đội hình (gợi ý cho UI/tool; chưa ảnh hưởng số liệu).</summary>
        public List<TroopType> FavouredTroops;

        public readonly List<FormationCell> Cells = new List<FormationCell>();
    }

    /// <summary>Tra đội hình theo Id. Thư viện rỗng = mọi tướng đi đường cũ (Rows/Formation khai tay).</summary>
    public sealed class FormationLibrary
    {
        private readonly Dictionary<string, FormationSpec> _byId =
            new Dictionary<string, FormationSpec>(StringComparer.OrdinalIgnoreCase);

        public int Count => _byId.Count;

        /// <summary>Thêm/ghi đè theo Id. Bỏ qua spec null hoặc thiếu Id (dữ liệu hỏng không được làm sập server).
        /// <para><paramref name="warnings"/> nhận lời cảnh báo cho NƠI GỌI in ra — lớp Sim không được biết tới
        /// Console/UnityEngine, nên nó trả thông tin ra ngoài thay vì tự in. null = im lặng như trước.
        /// Bỏ qua và ĐÈ trong im lặng chính là căn bệnh fallback im lặng: người soạn chép-dán một đội hình,
        /// quên đổi Id, rồi ngồi tự hỏi vì sao bản mình sửa không có tác dụng.</para></summary>
        public void Add(FormationSpec spec, List<string> warnings = null)
        {
            if (spec == null)
            {
                warnings?.Add("thư viện đội hình: bỏ qua một mục rỗng (null).");
                return;
            }
            if (string.IsNullOrEmpty(spec.Id))
            {
                warnings?.Add($"thư viện đội hình: bỏ qua đội hình THIẾU Id (Name = '{spec.Name}') — Id là khoá bắt buộc.");
                return;
            }
            if (_byId.ContainsKey(spec.Id))
                warnings?.Add($"thư viện đội hình: Id '{spec.Id}' khai TRÙNG — bản khai SAU đè bản trước.");
            _byId[spec.Id] = spec;
        }

        /// <summary>null nếu không có — nơi gọi phải rơi về đường cũ, KHÔNG ném lỗi.</summary>
        public FormationSpec Get(string id)
            => (!string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out var s)) ? s : null;
    }
}

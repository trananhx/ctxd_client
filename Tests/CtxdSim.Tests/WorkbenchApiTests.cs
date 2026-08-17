using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Server.Workbench;

namespace Ctxd.Tests
{
    /// <summary>Hợp đồng API của bàn công cụ web. Trang web KHÔNG tự khai bảng mô tả —
    /// nó hỏi máy chủ, nên hình dạng JSON này là hợp đồng phải giữ.</summary>
    public class WorkbenchApiTests
    {
        [Fact]
        public void Schema_Json_Co_Du_7_Bang_Va_Moi_Truong_Deu_Co_Nhan_Tieng_Viet()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());

            Assert.Equal(Ctxd.Config.ConfigSchema.All.Count, arr.Count);
            foreach (var t in arr)
            {
                Assert.False(string.IsNullOrWhiteSpace((string)t["id"]));
                Assert.False(string.IsNullOrWhiteSpace((string)t["name"]));
                Assert.NotEmpty(t["fields"]);
                foreach (var f in t["fields"])
                {
                    Assert.False(string.IsNullOrWhiteSpace((string)f["name"]));
                    Assert.False(string.IsNullOrWhiteSpace((string)f["desc"]),
                        $"{t["id"]}.{f["name"]} thiếu mô tả");
                    Assert.False(string.IsNullOrWhiteSpace((string)f["kindVi"]),
                        $"{t["id"]}.{f["name"]} thiếu tên kiểu tiếng Việt");
                }
            }
        }

        [Fact]
        public void Schema_Json_Cho_Truong_Chon_Liet_Ke_Du_Gia_Tri_Hop_Le()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());
            var cell = arr.First(t => (string)t["id"] == "cell");
            var troop = cell["fields"].First(f => (string)f["name"] == "Troop");

            var allowed = troop["allowed"].Select(x => (string)x).ToArray();
            Assert.Equal(new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" }, allowed);
        }

        [Fact]
        public void Schema_Json_Giu_Duoc_Tro_Toi_Dau_Cua_Truong_Tham_Chieu()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());
            var general = arr.First(t => (string)t["id"] == "general");
            var fid = general["fields"].First(f => (string)f["name"] == "FormationId");

            Assert.Equal("formation", (string)fid["refTarget"]);
        }
    }
}

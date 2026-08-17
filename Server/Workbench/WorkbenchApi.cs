using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Ctxd.Config;

namespace Ctxd.Server.Workbench
{
    /// <summary>
    /// Phần "trả lời câu hỏi" của bàn công cụ web — nơi duy nhất biến bảng mô tả
    /// <see cref="ConfigSchema"/> thành JSON cho trình duyệt đọc.
    /// <para><b>VÌ SAO có lớp này thay vì để trang web tự khai:</b> cả đợt trước dựng lên nguyên tắc
    /// "bảng mô tả 106 trường là nguồn sự thật DUY NHẤT", có test reflection ép nó không lệch khỏi
    /// code. Nếu JavaScript tự khai nhãn trường / danh sách giá trị hợp lệ thì có HAI nguồn, và chúng
    /// sẽ trôi xa nhau trong im lặng — thêm một binh chủng vào enum là trang web vẫn hiện 5 lựa chọn
    /// cũ mà không ai biết. Nên trang web KHÔNG khai gì cả, nó HỎI đường <c>/api/schema</c> này.</para>
    /// <para>Tên kiểu tiếng Việt lấy thẳng từ <see cref="ConfigDocGen.TenKieu"/> — cùng bảng dịch mà
    /// tài liệu <c>docs/config-reference.md</c> đang dùng. Cố tình KHÔNG chép ra bảng thứ hai: web và
    /// tài liệu phải gọi một trường bằng cùng một chữ, nếu không người dùng đọc tài liệu rồi mở web
    /// lại thấy hai tên khác nhau cho cùng một thứ.</para>
    /// <para>THUẦN C# — không đụng UnityEngine — để bộ test biên dịch được lớp này mà không cần Unity.</para>
    /// </summary>
    public static class WorkbenchApi
    {
        /// <summary>
        /// Toàn bộ bảng mô tả dưới dạng JSON: một MẢNG các bảng loại đối tượng, theo đúng thứ tự đăng ký
        /// trong <see cref="ConfigSchema.All"/> (tất định — trang web dựa vào đó để xếp menu).
        /// <para>Hình dạng mỗi bảng: <c>{ id, name, owner, fields: [ { name, kind, kindVi, default, desc,
        /// allowed, refTarget, required, isList } ] }</c>. Đây là HỢP ĐỒNG, có test giữ — đổi tên khoá
        /// là gãy trang web, nên đổi thì phải đổi cả hai đầu cùng lúc.</para>
        /// <para>In thụt lề chứ không nén: đây là công cụ chạy trên máy cá nhân, người dùng sẽ mở thẳng
        /// <c>/api/schema</c> trong trình duyệt để soi khi trang web hiện sai — vài KB thừa đổi lấy việc
        /// đọc được bằng mắt là món hời.</para>
        /// </summary>
        public static string SchemaJson()
        {
            var arr = new JArray();
            foreach (var t in ConfigSchema.All)
            {
                var fields = new JArray();
                foreach (var f in t.Fields)
                {
                    fields.Add(new JObject
                    {
                        ["name"]      = f.Name,
                        // kind = tên enum TIẾNG ANH: dành cho JavaScript rẽ nhánh chọn ô nhập (switch/case).
                        ["kind"]      = f.Kind.ToString(),
                        // kindVi = chữ hiện cho NGƯỜI đọc. Hai vai khác nhau nên phải là hai khoá khác nhau:
                        // gộp lại thì hoặc code rẽ nhánh theo tiếng Việt (mong manh), hoặc người dùng đọc tiếng Anh.
                        ["kindVi"]    = ConfigDocGen.TenKieu(f.Kind),
                        ["default"]   = f.Default ?? "",
                        ["desc"]      = f.Desc ?? "",
                        // null (chứ không phải mảng rỗng) = "trường này KHÔNG có danh sách giá trị cố định".
                        // Mảng rỗng sẽ nói dối rằng có danh sách nhưng không giá trị nào hợp lệ.
                        ["allowed"]   = f.Allowed == null ? (JToken)JValue.CreateNull() : new JArray(f.Allowed),
                        ["refTarget"] = string.IsNullOrEmpty(f.RefTarget) ? (JToken)JValue.CreateNull() : f.RefTarget,
                        ["required"]  = f.Required,
                        ["isList"]    = f.IsList,
                    });
                }

                arr.Add(new JObject
                {
                    ["id"]     = t.Id,
                    ["name"]   = t.Name,
                    ["owner"]  = t.Owner ?? "",
                    ["fields"] = fields,
                });
            }
            return arr.ToString(Formatting.Indented);
        }
    }
}

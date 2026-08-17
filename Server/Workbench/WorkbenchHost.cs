using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace Ctxd.Server.Workbench
{
    /// <summary>
    /// Máy chủ web CỤC BỘ của bàn công cụ config — phục vụ trang giao diện (HTML/CSS/JS) và các đường
    /// <c>/api/...</c> mà trang đó hỏi.
    /// <para><b>VÌ SAO là web chứ không phải một cửa sổ trong Unity:</b> người được bàn giao repo để
    /// config game không nhất thiết mở nổi Unity, còn trình duyệt thì máy nào cũng có. Đổi lại, ràng
    /// buộc quan trọng nhất là trang web KHÔNG được tự khai lại bảng mô tả trường — nó phải hỏi
    /// <see cref="WorkbenchApi"/>. Xem lý do đầy đủ ở đầu lớp đó.</para>
    /// <para><b>CHỈ nghe 127.0.0.1</b>, cố ý không mở ra mạng ngoài: công cụ này sẽ có quyền GHI FILE
    /// config ở bước sau, nên nó phải là thứ chỉ người ngồi trước máy chạm được. Không có xác thực,
    /// và cũng không cần — vì không có ai khác tới được.</para>
    /// </summary>
    public static class WorkbenchHost
    {
        /// <summary>Cổng mặc định. Cố ý KHÁC 5005 (cổng server trận đánh) để hai thứ chạy cùng lúc được.</summary>
        public const int CongMacDinh = 5177;

        /// <summary>Đuôi file được phép phục vụ, kèm kiểu nội dung. Đây là DANH SÁCH TRẮNG chứ không
        /// phải danh sách đen: thư mục <c>www</c> hôm nay chỉ có ba loại này, và một danh sách trắng
        /// thì thêm file lạ vào đó cũng không tự nhiên phát ra ngoài được.</summary>
        private static string KieuNoiDung(string duoi)
        {
            switch (duoi.ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css":  return "text/css; charset=utf-8";
                case ".js":   return "application/javascript; charset=utf-8";
                default:      return null;   // null = KHÔNG phục vụ
            }
        }

        /// <summary>
        /// Bật máy chủ và chạy tới khi bấm Ctrl+C (hàm này CHẶN luồng gọi).
        /// </summary>
        /// <param name="port">Cổng nghe trên 127.0.0.1.</param>
        /// <param name="webRoot">Thư mục chứa index.html và bạn bè. Mọi đường dẫn file bị giam trong đây.</param>
        /// <param name="dataDir">Thư mục dữ liệu config (Server/data). Bước này mới chỉ ĐỌC ra để in cho
        /// người dùng biết mình đang sửa bộ dữ liệu nào — các đường ghi file thuộc bước sau.</param>
        public static void Start(int port, string webRoot, string dataDir)
        {
            string prefix = $"http://127.0.0.1:{port}/";
            var listener = new HttpListener();
            listener.Prefixes.Add(prefix);

            try { listener.Start(); }
            catch (HttpListenerException e)
            {
                // Hai kiểu hỏng hay gặp, và cả hai đều KHÔNG đọc được từ thông báo gốc của Windows.
                Console.WriteLine($"[bàn công cụ] KHÔNG mở được {prefix} — {e.Message}");
                Console.WriteLine("[bàn công cụ] thường là do: (a) cổng đang bị chương trình khác chiếm — chạy lại với");
                Console.WriteLine($"              cổng khác, vd '-- workbench {port + 3}'; hoặc (b) Windows đòi đăng ký");
                Console.WriteLine($"              trước: netsh http add urlacl url={prefix} user=%USERNAME%");
                throw;
            }

            Console.WriteLine($"[bàn công cụ] thư mục trang web: '{webRoot}'"
                              + (Directory.Exists(webRoot) ? "" : "  ← KHÔNG TỒN TẠI, trang sẽ trắng"));
            Console.WriteLine($"[bàn công cụ] thư mục dữ liệu config: '{dataDir}'");
            Console.WriteLine($"[bàn công cụ] đang chạy — mở {prefix} trong trình duyệt. Ctrl+C để tắt.");

            // Ctrl+C: chặn hành vi giết tiến trình mặc định rồi Stop() cho tử tế. Stop() làm
            // GetContext() đang chờ bên dưới ném ra, đó chính là cách vòng lặp biết đường thoát.
            Console.CancelKeyPress += (s, e) =>
            {
                e.Cancel = true;
                Console.WriteLine("\n[bàn công cụ] nhận Ctrl+C, đang tắt…");
                try { listener.Stop(); } catch { /* đang tắt rồi thì thôi */ }
            };

            while (true)
            {
                HttpListenerContext ctx;
                try { ctx = listener.GetContext(); }
                catch (HttpListenerException) { break; }    // Stop() từ Ctrl+C
                catch (ObjectDisposedException) { break; }
                catch (InvalidOperationException) { break; }

                // Phục vụ TUẦN TỰ, không đẩy sang thread pool: một người dùng, payload vài chục KB,
                // mỗi lượt xong trong tích tắc. Đổi lấy việc không phải nghĩ về tranh chấp khi bước sau
                // thêm đường GHI FILE — hai lượt ghi chồng nhau là cách đánh mất công sức người dùng.
                try { PhucVu(ctx, webRoot); }
                catch (Exception ex)
                {
                    Console.WriteLine($"[bàn công cụ] lỗi khi phục vụ '{ctx.Request?.RawUrl}': {ex.Message}");
                    try { TraLoi(ctx, 500, "text/plain; charset=utf-8", "Lỗi máy chủ: " + ex.Message); } catch { }
                }
            }

            try { listener.Close(); } catch { }
            Console.WriteLine("[bàn công cụ] đã tắt.");
        }

        /// <summary>Định tuyến một yêu cầu: <c>/api/...</c> đi một đường, còn lại là file tĩnh.</summary>
        private static void PhucVu(HttpListenerContext ctx, string webRoot)
        {
            var req = ctx.Request;
            if (!string.Equals(req.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                TraLoi(ctx, 405, "text/plain; charset=utf-8", "Chỉ nhận GET.");
                return;
            }

            string duongDan = req.Url.AbsolutePath;
            Console.WriteLine($"[bàn công cụ] GET {duongDan}");

            if (duongDan == "/api/schema")
            {
                TraLoi(ctx, 200, "application/json; charset=utf-8", WorkbenchApi.SchemaJson());
                return;
            }
            if (duongDan.StartsWith("/api/", StringComparison.Ordinal))
            {
                TraLoi(ctx, 404, "application/json; charset=utf-8",
                       "{\"error\":\"không có đường API này\"}");
                return;
            }

            FileTinh(ctx, webRoot, duongDan);
        }

        /// <summary>
        /// Phục vụ một file trong <paramref name="webRoot"/>. Ba lớp chặn đi ra ngoài thư mục đó, cố ý
        /// chồng lên nhau vì mỗi lớp bịt một lỗ khác nhau:
        /// <list type="number">
        /// <item>soi chuỗi SAU KHI giải mã <c>%xx</c> — nếu soi trước thì <c>%2e%2e</c> lọt thẳng qua;</item>
        /// <item>chỉ nhận đuôi trong danh sách trắng (xem <see cref="KieuNoiDung"/>);</item>
        /// <item>ghép xong đường dẫn thật thì đối chiếu lại phải nằm TRONG webRoot — lưới cuối, bắt cả
        /// những cách lách chưa ai nghĩ ra (junction, tên 8.3, ký tự lạ của Windows).</item>
        /// </list>
        /// </summary>
        private static void FileTinh(HttpListenerContext ctx, string webRoot, string duongDan)
        {
            if (duongDan == "/" || string.IsNullOrEmpty(duongDan)) duongDan = "/index.html";

            // Lớp 1. Uri đã tự rút gọn "/../" giúp, nhưng vẫn soi cả bản THÔ lẫn bản giải mã: bản thô bắt
            // được ý đồ, bản giải mã bắt được kiểu che dấu bằng %xx.
            string giaiMa = Uri.UnescapeDataString(duongDan);
            string tho = ctx.Request.RawUrl ?? "";
            if (giaiMa.Contains("..") || tho.Contains("..") ||
                giaiMa.Contains('\\') || giaiMa.Contains(':') || giaiMa.Contains('\0'))
            {
                TraLoi(ctx, 403, "text/plain; charset=utf-8", "Đường dẫn không hợp lệ.");
                return;
            }

            string tuongDoi = giaiMa.TrimStart('/');
            if (tuongDoi.Length == 0) { TraLoi(ctx, 403, "text/plain; charset=utf-8", "Đường dẫn không hợp lệ."); return; }

            // Lớp 2. Danh sách trắng đuôi file.
            string kieu = KieuNoiDung(Path.GetExtension(tuongDoi));
            if (kieu == null)
            {
                TraLoi(ctx, 404, "text/plain; charset=utf-8",
                       "Không phục vụ loại file này (chỉ .html/.css/.js).");
                return;
            }

            // Lớp 3. Lưới cuối: đường dẫn thật phải nằm trong webRoot.
            string goc = Path.GetFullPath(webRoot);
            if (!goc.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                goc += Path.DirectorySeparatorChar;
            string that;
            try { that = Path.GetFullPath(Path.Combine(goc, tuongDoi)); }
            catch (Exception) { TraLoi(ctx, 403, "text/plain; charset=utf-8", "Đường dẫn không hợp lệ."); return; }
            if (!that.StartsWith(goc, StringComparison.OrdinalIgnoreCase))
            {
                TraLoi(ctx, 403, "text/plain; charset=utf-8", "Đường dẫn không hợp lệ.");
                return;
            }

            if (!File.Exists(that))
            {
                TraLoi(ctx, 404, "text/plain; charset=utf-8", $"Không có file '{tuongDoi}'.");
                return;
            }

            TraLoi(ctx, 200, kieu, File.ReadAllText(that, Encoding.UTF8));
        }

        /// <summary>Viết một lượt trả lời rồi đóng. Luôn UTF-8: mọi chữ trong dự án này là tiếng Việt,
        /// mặc định của HttpListener sẽ làm dấu thanh thành dấu hỏi.</summary>
        private static void TraLoi(HttpListenerContext ctx, int status, string contentType, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body ?? "");
            var res = ctx.Response;
            res.StatusCode = status;
            res.ContentType = contentType;
            res.ContentEncoding = Encoding.UTF8;
            res.ContentLength64 = bytes.LongLength;
            // Công cụ cục bộ, dữ liệu đổi mỗi lần sửa config: bộ nhớ đệm của trình duyệt ở đây chỉ
            // gây ra cảnh "sửa xong mà web không đổi" — thứ tốn hàng giờ mới đoán ra.
            res.Headers["Cache-Control"] = "no-store";
            using (var os = res.OutputStream) os.Write(bytes, 0, bytes.Length);
        }
    }
}

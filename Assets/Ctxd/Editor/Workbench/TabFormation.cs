using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.EditorTools
{
    /// <summary>
    /// Tab XẾP ĐỘI HÌNH — cái tab mà cả nhánh công cụ này sinh ra để phục vụ: kéo thả ô quân trên
    /// một cái sân, thấy ngay chỗ đứng, đổi qua lại giữa thế chờ và thế chiến.
    /// <para><b>Ràng buộc số một: tab này KHÔNG TỰ TÍNH.</b> Bám lưới, soi gương, dàn đều, hoàn tác,
    /// đổi thế, luật "EX rơi về X" — tất cả gọi thẳng <see cref="FormationEditModel"/>; đọc/ghi đĩa
    /// gọi thẳng <see cref="ConfigDocStore"/>. Phép toán DUY NHẤT được phép nằm ở đây là đổi toạ độ
    /// SÂN ⇄ MÀN HÌNH — thứ không có nghĩa gì ngoài việc vẽ. Nếu thấy mình đang viết một luật đội
    /// hình trong <c>OnGUI</c> thì mang nó về mô hình kèm một test, vì <c>OnGUI</c> gần như không
    /// kiểm thử tự động được.</para>
    /// <para><b>Ràng buộc số hai: Y ÂM = VỀ PHÍA ĐỊCH = LÊN TRÊN màn hình.</b> Trục màn hình vốn
    /// hướng xuống, nên phép đổi ở đây CỘNG thẳng Y chứ không lật dấu — và không chỗ nào khác được
    /// lật dấu bù lại. Sân luôn vẽ sẵn mũi tên "↑ hướng địch" để không ai phải nhớ quy ước này.</para>
    /// </summary>
    sealed class TabFormation : IWorkbenchTab
    {
        // ── Kích thước bố cục (px) ───────────────────────────────────────────────
        const float CotTrai = 250f;
        const float CotPhai = 300f;
        const float CaoSan = 460f;
        const float PxMin = 24f, PxMax = 140f;

        /// <summary>Cạnh ô = bấy nhiêu phần của một đơn vị sân. Nhỏ hơn 1 để hai ô cạnh nhau còn
        /// hở ra một khe — dính liền thì không đếm được có mấy ô.</summary>
        const float CanhO = 0.62f;

        // ── Trạng thái ───────────────────────────────────────────────────────────
        string _dir;                       // thư mục dữ liệu đã nạp (lấy từ cửa sổ, KHÔNG tự dò)
        bool _daThuNap;                    // đã thử nạp cho _dir này chưa (nạp hỏng thì đừng thử lại mỗi frame)
        FormationLibraryDto _lib;
        string _loiNap = "", _loiLuu = "";

        /// <summary>"Dấu" của formations.json ở lần ta ĐỌC (hoặc GHI) gần nhất — xem
        /// <see cref="ConfigDocStore.DauFile"/>. Là thứ duy nhất cho biết có ai sửa file từ bên
        /// ngoài trong lúc Unity biên dịch lại hay không.</summary>
        string _dauFileLucNap = "";

        /// <summary>Ảnh chụp phiên KHÔNG áp được vì file đã bị sửa từ bên ngoài — đang chờ người
        /// dùng chọn một trong hai đường. Khác null nghĩa là khung xung đột đang hiện.</summary>
        FormationEditSession _phienXungDot;

        int _iDoiHinh = -1;
        FormationEditModel _mh;

        /// <summary>Cấu trúc THƯ VIỆN (thêm / xoá / đổi Id một đội hình) đã đổi mà chưa ghi ra đĩa.
        /// <para>Tách hẳn khỏi cờ bẩn của <see cref="FormationEditModel"/> vì hai thứ khác nhau:
        /// mô hình chỉ biết MỘT đội hình, nên xoá đội hình cuối cùng xong <c>_mh</c> thành null và
        /// cửa sổ sẽ báo "sạch" cho một lần xoá chưa hề ra tới đĩa — người dùng đóng cửa sổ, mở lại,
        /// thấy nó còn nguyên.</para></summary>
        bool _thuVienBan;

        /// <summary>
        /// Những đội hình VỪA TẠO trong phiên này mà chưa hề ra tới đĩa (nhận diện theo ĐỐI TƯỢNG,
        /// không theo Id — Id còn đổi được).
        /// <para>Để làm gì: lúc Unity sắp nạp lại miền ứng dụng, ảnh chụp phiên phải nói rõ đội hình
        /// đang mở có trong file hay không, vì hai ca "tra Id không thấy" được xử NGƯỢC nhau (xem
        /// <see cref="FormationEditSession.ChuaCoTrongFile"/>). Một cờ đúng/sai không đủ: thêm A rồi
        /// thêm B rồi xoá B thì cái đang mở lại là A — vẫn chưa có trên đĩa.</para></summary>
        readonly HashSet<FormationDto> _chuaRaDia = new HashSet<FormationDto>();

        /// <summary>Id đang GÕ DỞ trong ô nhập, chưa áp vào thư viện. Phải là bản nháp chứ không
        /// phải gán thẳng mỗi phím: đổi Id có thể làm hỏng chỗ khác nên nó cần một hộp thoại xác
        /// nhận, mà hộp thoại bật lên theo từng phím gõ thì không ai dùng nổi.</summary>
        string _idNhap = "";

        /// <summary>Lý do lần đổi Id gần nhất bị từ chối (tiếng Việt, do
        /// <see cref="FormationLibraryEdit"/> nói). "" = không có gì để báo.</summary>
        string _loiSuaId = "";

        /// <summary>Khung nhắc dưới ô Id sẽ vẽ ở lần này: 0 = không vẽ · 1 = câu lỗi · 2 = "bấm Đổi
        /// mới áp". Chốt Ở SỰ KIỆN LAYOUT và giữ nguyên cho cả frame — xem <see cref="VeOSuaId"/>.</summary>
        int _khungNhacId;

        Vector2 _cuonDS, _cuonPhai;
        float _pxDonVi = 62f;
        int _hangMoi;

        bool _dangKeo;
        Vector2 _lechKeo;
        int _idKeo;

        /// <summary>Yêu cầu mở đội hình khác, XỬ LÝ Ở CUỐI <see cref="Draw"/>: hộp thoại hỏi "còn
        /// thay đổi chưa lưu" mà bật lên giữa chừng thì các nhóm layout của IMGUI đang mở dở.</summary>
        int _xinMo = -1;

        /// <summary>Việc sửa cả THƯ VIỆN mà người dùng vừa bấm. Cũng để dành tới cuối
        /// <see cref="Draw"/> và cùng một lý do với <see cref="_xinMo"/>, cộng một lý do nữa: ba
        /// việc này đổi số phần tử của danh sách, mà vòng lặp vẽ danh sách đang chạy dở.</summary>
        enum Lenh { Khong, Them, NhanBan, Xoa, DoiId, GiuBanDia, DungBanSuaDo, NapLai }

        Lenh _xinLenh;

        ConfigIssue _choXem;

        /// <summary>Chuỗi phiên nhận từ cửa sổ lúc <c>OnEnable</c>, chờ áp khi đã nạp xong thư viện.</summary>
        string _phienCho;

        /// <summary>Canh chừng formations.json bị sửa từ bên ngoài cửa sổ.</summary>
        readonly TheoDoiFile _theoDoi = new TheoDoiFile();

        /// <summary>Lời báo "file vừa bị sửa từ bên ngoài mà bạn đang có việc dở" — hiện tới khi tự tắt.</summary>
        string _canhBaoNgoai;

        /// <summary>Lời báo "vừa qua một lần biên dịch lại" — hiện cho tới khi người dùng tự tắt.
        /// Khôi phục trong IM LẶNG cũng nguy hiểm gần bằng mất trong im lặng: người dùng phải biết
        /// mình đang cầm một bản CHƯA LƯU và ngăn xếp hoàn tác đã bị cắt.</summary>
        string _canhBaoPhien;

        // ── Giao kèo với cửa sổ ──────────────────────────────────────────────────

        public string Title => "Đội hình";

        public string MoTa => "Kéo thả ô quân trên sân để xếp đội hình: ai đứng đâu ở thế chờ, "
                            + "ai xông lên đâu khi giáp lá cà. Ghi vào formations.json.";

        /// <summary>Có gì chưa ghi ra đĩa không — CẢ ô quân của đội hình đang mở LẪN cấu trúc thư
        /// viện (vừa thêm / xoá / đổi Id một đội hình).</summary>
        public bool Dirty => _thuVienBan || DoiHinhBan;

        /// <summary>Luôn đúng một file: cả thư viện nằm chung trong formations.json.</summary>
        public string[] FileSeGhi => new[] { FormationLoader.FileName };

        /// <summary>Riêng ĐỘI HÌNH ĐANG MỞ có thay đổi chưa lưu hay không.
        /// <para>Phân biệt với <see cref="Dirty"/> cho ba chỗ: chấm "●" trong danh sách (nó nói về
        /// một dòng cụ thể), hộp thoại hỏi trước khi RỜI đội hình, và lời nhắn của khay soát lỗi.
        /// Rời đội hình không làm mất phần thư viện — nó vẫn nằm trong <c>_lib</c> — nên hỏi ở đó
        /// là hỏi thừa, mà hộp thoại hỏi thừa thì người dùng bấm bừa cho xong.</para></summary>
        bool DoiHinhBan => _mh != null && _mh.Dirty;

        public bool Save(out string error)
        {
            if (_lib == null)
            {
                error = "chưa mở được thư viện đội hình nên không có gì để lưu.";
                return false;
            }

            // Tab này hiện CÙNG một câu cảnh báo với mọi tab khác, và câu đó HỨA rằng bấm Lưu sẽ bị
            // từ chối. Không có đoạn dưới đây thì lời hứa ấy là nói dối. Ở tab này cái mất còn đau
            // hơn: formations.json là MỘT file chứa CẢ THƯ VIỆN, nên ghi đè là mất mọi đội hình
            // người khác vừa thêm, chứ không riêng cái đang mở.
            if (ConfigDocStore.FileDaDoiTuLucNap(_dir, FormationLoader.FileName, _dauFileLucNap))
            {
                error = $"KHÔNG ghi '{FormationLoader.FileName}': từ lúc tab này đọc nó tới giờ, file trên "
                      + "đĩa đã bị SỬA TỪ BÊN NGOÀI (lệnh genformations, git checkout, hay một cửa sổ "
                      + "khác). File này chứa CẢ thư viện, nên ghi đè bây giờ là xoá luôn những đội hình "
                      + "bên kia vừa thêm. Bấm \"Nạp lại từ đĩa\" rồi xếp lại.";
                return false;
            }
            // Dựng bản mới BÊN CẠNH rồi mới thay: ghi hỏng thì thư viện trong RAM còn nguyên như cũ,
            // người dùng bấm Lưu lại được mà không phải nạp lại từ đầu.
            var tam = new FormationLibraryDto();
            tam.Formations.AddRange(_lib.Formations);
            // Đội hình đang mở nằm trong mô hình (mới nhất), phần còn lại lấy thẳng từ thư viện.
            // KHÔNG mở đội hình nào cũng lưu được: lúc vừa xoá cái cuối cùng thì đó đúng là việc
            // duy nhất còn phải ghi.
            if (_mh != null && _iDoiHinh >= 0 && _iDoiHinh < tam.Formations.Count)
                tam.Formations[_iDoiHinh] = _mh.ToDto();

            if (!ConfigDocStore.WriteFormations(_dir, tam, out error)) return false;

            _lib = tam;
            _thuVienBan = false;
            _chuaRaDia.Clear();                 // vừa ghi xong: KHÔNG còn cái nào "chưa ra tới đĩa"
            // File vừa đổi — do CHÍNH TA. Không cập nhật dấu thì lần biên dịch lại kế tiếp sẽ tưởng
            // người khác vừa sửa file và hỏi một câu xung đột hoàn toàn vô cớ.
            _dauFileLucNap = ConfigDocStore.DauFile(_dir, FormationLoader.FileName);
            if (_mh != null) _mh.MarkSaved();   // KHÔNG nạp lại: nạp lại là quét sạch ngăn xếp hoàn tác
            _loiLuu = "";
            return true;
        }

        /// <summary>Khay soát lỗi trỏ tới một chỗ trong formations.json: mở đúng đội hình và chọn
        /// đúng ô. Đường dẫn có dạng <c>Formations[2](muiten).Cells[3].Troop</c>.
        /// <para>Đang có thay đổi chưa lưu thì KHÔNG tự nhảy sang đội hình khác — nhảy là mất sạch
        /// công người ta vừa xếp. Chỉ ghi lại lời nhắn, người dùng tự bấm sang.</para>
        /// <para>Việc nhảy để dành tới lần VẼ kế tiếp: người dùng bấm dòng lỗi lúc đang đứng ở tab
        /// khác, mà tab này chỉ đọc thư viện ở lần vẽ đầu tiên của nó — làm ngay tại đây thì
        /// <c>_lib</c> còn null và không nhảy được đi đâu.</para></summary>
        public void Reveal(ConfigIssue issue)
        {
            _choXem = issue;
            _choXemChuaXu = issue != null;
        }

        /// <summary>Còn một lời nhắn của khay soát lỗi chưa kịp đem ra mở đội hình.</summary>
        bool _choXemChuaXu;

        void ThuChiChoXem()
        {
            if (!_choXemChuaXu) return;
            _choXemChuaXu = false;
            if (_choXem == null || _lib == null) return;

            int f = ChiSoTrong(_choXem.Path, "Formations[");
            if (f >= 0 && f < _lib.Formations.Count && f != _iDoiHinh)
            {
                if (DoiHinhBan) return;            // giữ nguyên, lời nhắn đã hiện ở cột trái
                MoDoiHinh(f);
            }
            int o = ChiSoTrong(_choXem.Path, "Cells[");
            if (o >= 0 && _mh != null && o < _mh.Cells.Count) _mh.Selected = o;
        }

        /// <summary>Ctrl+Z của cửa sổ. Ngăn xếp nằm trong <see cref="FormationEditModel"/> (có test),
        /// tab chỉ bấm nút.</summary>
        public string HoanTac()
        {
            if (_mh == null) return "Chưa mở đội hình nào";
            if (!_mh.CanUndo) return "Hết bước để hoàn tác";
            _mh.Undo();
            return "";
        }

        // ── Sống qua lần Unity nạp lại miền ứng dụng ─────────────────────────────
        //
        //  Mỗi lần biên dịch lại script là mọi đối tượng C# trong Editor bị vứt đi và dựng lại.
        //  Không gói lại thì người dùng xếp quân hai mươi phút, sực nhớ sửa một dòng C#, quay lại
        //  thấy sân trống — và KHÔNG MỘT LỜI báo là vừa mất cái gì.

        /// <summary>Gói việc đang làm dở. Gói CẢ THƯ VIỆN khi nó còn thay đổi chưa lưu — nếu chỉ gói
        /// đội hình đang mở thì "thêm A, chuyển sang B, Unity biên dịch lại" là A bốc hơi không một
        /// lời. Thư viện SẠCH thì không gói (đọc lại từ đĩa ra đúng thế), và nhờ vậy cũng không có
        /// cớ gì để hỏi câu xung đột khi người dùng chẳng có gì chưa lưu.</summary>
        public string LuuPhien()
            => FormationEditSession.Pack(_mh, _iDoiHinh, DoiHinhDangMoChuaRaDia,
                                         _thuVienBan ? _lib : null, _thuVienBan, _dauFileLucNap);

        /// <summary>Đội hình ĐANG MỞ có phải thứ vừa tạo mà chưa hề ghi ra đĩa không. Đây là mảnh
        /// tin duy nhất giúp lần khôi phục sau phân biệt "đội hình mới chưa lưu" với "đội hình bị
        /// người khác xoá khỏi file" — hai ca xử ngược nhau.</summary>
        bool DoiHinhDangMoChuaRaDia
            => CoDoiHinhDangMo && _chuaRaDia.Contains(_lib.Formations[_iDoiHinh]);

        public void KhoiPhucPhien(string phien) => _phienCho = phien;

        /// <summary>Áp ảnh chụp phiên trước lên thư viện VỪA NẠP LẠI — gọi ngay sau khi đọc file, vì
        /// trước đó chưa có thư viện để mà tra đội hình nào.
        /// <para>Không tìm ra chỗ thì đi một trong HAI đường, tuỳ
        /// <see cref="FormationEditSession.ChuaCoTrongFile"/>: đội hình vừa tạo chưa kịp lưu thì đặt
        /// lại vào thư viện (không thì mất trắng); còn đội hình bị người khác xoá khỏi file thì KÊU
        /// TO chứ tuyệt đối không lặng lẽ hồi sinh — dựng lại thứ người ta cố ý xoá rồi bấm Lưu là
        /// ghi đè lên file của họ.</para></summary>
        void ApPhienDaCat()
        {
            var p = FormationEditSession.Unpack(_phienCho);
            _phienCho = null;
            if (p == null || _lib == null) return;

            // ── Ảnh chụp có mang CẢ THƯ VIỆN: đây là đường chính kể từ khi gói cả thư viện ──
            if (p.CoThuVien)
            {
                if (p.FileDaDoiTuBenNgoai(_dauFileLucNap))
                {
                    // Trong lúc Unity biên dịch lại, formations.json trên đĩa ĐÃ ĐỔI (server ghi đè,
                    // git checkout, hay người thứ hai). Đè bản sửa dở lên đó là xoá việc của họ
                    // trong im lặng. Giữ nguyên bản VỪA ĐỌC TỪ ĐĨA và để người dùng tự chọn.
                    _phienXungDot = p;
                    return;
                }
                ApThuVienTuPhien(p, false);
                return;
            }

            bool vuaTao = false;
            int i = p.TimChoTrong(_lib.Formations);
            if (i < 0)
            {
                if (!p.ChuaCoTrongFile)
                {
                    _canhBaoPhien = $"Unity vừa biên dịch lại script. Bản sửa dở của đội hình \"{p.Id}\" ĐÃ được "
                                  + "giữ lại, nhưng trong formations.json không còn chỗ nào nhận nó (đội hình bị "
                                  + "xoá hoặc đổi Id từ bên ngoài) nên KHÔNG khôi phục được. Kiểm lại file trước "
                                  + "khi bấm Lưu.";
                    return;
                }
                // Đội hình VỪA TẠO chưa kịp Lưu: file không có nó là chuyện đương nhiên, không phải
                // dấu hiệu ai đó vừa xoá. Đặt lại đúng chỗ cũ, giữ nguyên trạng thái CHƯA LƯU.
                i = FormationLibraryEdit.DatLai(_lib, p.DoiHinh, p.ChiSo);
                if (i < 0) return;
                vuaTao = true;
                _thuVienBan = true;
                _chuaRaDia.Add(_lib.Formations[i]);
            }

            _iDoiHinh = i;
            _mh = p.DungLaiMoHinh();
            DongBoOSuaId();

            if (vuaTao)
                _canhBaoPhien = $"Unity vừa biên dịch lại script. Đội hình \"{p.Id}\" bạn VỪA TẠO chưa kịp Lưu "
                              + "nên nó không có trong formations.json — nội dung đã được ĐẶT LẠI vào thư viện và "
                              + "vẫn đang ở trạng thái CHƯA LƯU (bấm Lưu mới ra tới đĩa). Lịch sử hoàn tác thì "
                              + "không giữ qua được, nút Hoàn tác bắt đầu lại từ đây.";
            else if (p.Dirty)
                _canhBaoPhien = "Unity vừa biên dịch lại script. Bản sửa DỞ đã được khôi phục và vẫn đang ở "
                              + "trạng thái CHƯA LƯU — nhưng LỊCH SỬ HOÀN TÁC thì không giữ qua được, nút "
                              + "Hoàn tác bắt đầu lại từ đây.";
        }

        /// <summary>Lấy CẢ THƯ VIỆN từ ảnh chụp phiên làm thư viện đang sửa, rồi mở lại đúng đội hình
        /// dở dang. <paramref name="deLenBanDia"/> = người dùng CHỦ ĐỘNG chọn đè lên bản trên đĩa
        /// (chỉ khung xung đột mới truyền true) — câu cảnh báo phải nói khác hẳn, vì đó là lúc thao
        /// tác Lưu tiếp theo sẽ xoá việc của người khác.</summary>
        void ApThuVienTuPhien(FormationEditSession p, bool deLenBanDia)
        {
            _lib = p.ThuVien;
            _thuVienBan = p.ThuVienBan;
            _chuaRaDia.Clear();

            int i = p.TimChoTrong(_lib.Formations);
            _iDoiHinh = i;
            _mh = i < 0 || p.DoiHinh == null ? null : p.DungLaiMoHinh();
            // Giữ lại "cái đang mở là đội hình mới" để lần biên dịch lại KẾ TIẾP vẫn còn chốt chặn
            // chống rơi-về-chỉ-số (xem FormationEditSession.ChuaCoTrongFile).
            if (i >= 0 && p.ChuaCoTrongFile) _chuaRaDia.Add(_lib.Formations[i]);
            DongBoOSuaId();

            int soDoiHinh = _lib.Formations.Count;
            _canhBaoPhien = deLenBanDia
                ? $"Bạn đã chọn DÙNG LẠI bản sửa dở ({soDoiHinh} đội hình). Bản trên đĩa đang KHÁC — "
                + "lần bấm Lưu tới sẽ ĐÈ LÊN nó (bản cũ vẫn còn ở file .bak cạnh đó). Muốn quay lại "
                + "bản trên đĩa thì bấm \"Thử nạp lại\" trước khi Lưu."
                : $"Unity vừa biên dịch lại script. Toàn bộ thư viện đang sửa ({soDoiHinh} đội hình, "
                + "gồm cả những đội hình vừa thêm chưa lưu) đã được khôi phục và vẫn đang ở trạng thái "
                + "CHƯA LƯU — bấm Lưu mới ra tới đĩa. Riêng LỊCH SỬ HOÀN TÁC thì không giữ qua được, "
                + "nút Hoàn tác bắt đầu lại từ đây.";
        }

        // ── Vẽ ───────────────────────────────────────────────────────────────────

        public void Draw(CtxdWorkbench w)
        {
            NapNeuCan(w.DataDir);
            ThuChiChoXem();

            // Vẽ TRƯỚC MỌI THỨ, kể cả trước lời báo lỗi nạp: đây là câu duy nhất cho người dùng biết
            // họ vừa đi qua một lần biên dịch lại và đang cầm cái gì trong tay.
            if (!string.IsNullOrEmpty(_canhBaoPhien))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(_canhBaoPhien, MessageType.Warning);
                if (GUILayout.Button("Đã hiểu", GUILayout.Width(90f))) _canhBaoPhien = null;
            }

            if (!string.IsNullOrEmpty(_canhBaoNgoai))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(_canhBaoNgoai, MessageType.Warning);
                if (GUILayout.Button("Đã hiểu", GUILayout.Width(90f))) _canhBaoNgoai = null;
            }

            VeKhungXungDot();

            if (_lib == null)
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(
                    string.IsNullOrEmpty(_loiNap) ? "chưa mở được thư viện đội hình." : _loiNap,
                    MessageType.Error);
                // Cố ý KHÔNG mở ra một thư viện rỗng cho bấm Lưu: một lần Lưu như thế là xoá trắng
                // toàn bộ đội hình của dự án.
                if (GUILayout.Button("Thử nạp lại", GUILayout.Width(120f))) _daThuNap = false;
                return;
            }

            EditorGUILayout.BeginHorizontal();
            VeCotThuVien();
            VeCotSan();
            VeCotO();
            EditorGUILayout.EndHorizontal();

            VeThanhDuoi();

            if (!string.IsNullOrEmpty(_loiLuu))
                EditorGUILayout.HelpBox(_loiLuu, MessageType.Error);

            // Xử lý ở CUỐI, khi mọi nhóm layout đã đóng: hộp thoại "còn thay đổi chưa lưu" là modal.
            if (_xinMo >= 0)
            {
                int muon = _xinMo;
                _xinMo = -1;
                if (DuocPhepRoiDoiHinh()) MoDoiHinh(muon);
            }

            if (_xinLenh != Lenh.Khong)
            {
                var lenh = _xinLenh;
                _xinLenh = Lenh.Khong;      // xoá lệnh TRƯỚC khi làm: hộp thoại hỏng cũng không kẹt lại
                LamLenhThuVien(lenh);
            }
        }

        // ── Sửa cả THƯ VIỆN ──────────────────────────────────────────────────────
        //
        //  Bốn việc dưới đây KHÔNG tự tính một luật nào: sinh Id, chép sâu, kiểm trùng, tìm chỗ
        //  tham chiếu đều nằm ở `FormationLibraryEdit` (thuần C#, có test). Phần ở đây chỉ là hỏi
        //  người dùng một câu tử tế rồi gọi đúng hàm.

        void LamLenhThuVien(Lenh lenh)
        {
            switch (lenh)
            {
                case Lenh.Them:    ThemDoiHinhMoi(); return;
                case Lenh.NhanBan: NhanBanDoiHinh(); return;
                case Lenh.Xoa:     XoaDoiHinh();     return;
                case Lenh.DoiId:   ApDoiId();        return;

                case Lenh.NapLai:  NapLaiTuDia();    return;

                case Lenh.GiuBanDia:
                    // Bỏ bản sửa dở: đúng thứ người dùng vừa CHỌN, nên không hỏi lại lần nữa.
                    _phienXungDot = null;
                    _canhBaoPhien = "Đã bỏ bản sửa dở và giữ nguyên bản trên đĩa.";
                    return;

                case Lenh.DungBanSuaDo:
                    var p = _phienXungDot;
                    _phienXungDot = null;
                    if (p != null) ApThuVienTuPhien(p, true);
                    return;
            }
        }

        void ThemDoiHinhMoi()
        {
            if (_lib == null || !DuocPhepRoiDoiHinh()) return;
            var moi = FormationLibraryEdit.ThemMoi(_lib, FormationLibraryEdit.GoiYIdMacDinh);
            if (moi == null) return;
            NhanDoiHinhVuaTao(moi);
        }

        void NhanBanDoiHinh()
        {
            if (!CoDoiHinhDangMo || !DuocPhepRoiDoiHinh()) return;
            // Nhân bản bản TRÊN ĐĨA/trong thư viện chứ không phải bản đang sửa dở — mà tới đây thì
            // hai bản đã bằng nhau, vì DuocPhepRoiDoiHinh vừa buộc lưu hoặc bỏ thay đổi.
            var ban = FormationLibraryEdit.NhanBan(_lib, _lib.Formations[_iDoiHinh].Id);
            if (ban == null)
            {
                _loiLuu = "không nhân bản được: đội hình đang mở chưa có Id (đặt Id cho nó trước đã).";
                return;
            }
            NhanDoiHinhVuaTao(ban);
        }

        /// <summary>Mở đội hình vừa sinh ra và ghi nhận thư viện đã bẩn.
        /// <para>Tìm chỗ bằng <c>IndexOf</c> chứ không đoán "cái cuối cùng": bản nhân bản nằm NGAY
        /// SAU bản gốc, không phải ở cuối danh sách.</para></summary>
        void NhanDoiHinhVuaTao(FormationDto moi)
        {
            _thuVienBan = true;       // chưa ra tới đĩa — nút Lưu phải sáng, đóng cửa sổ phải hỏi
            // Ghi sổ "chưa ra tới đĩa": nhờ nó mà một lần Unity biên dịch lại giữa chừng không
            // thổi bay đội hình vừa tạo (xem FormationEditSession.ChuaCoTrongFile).
            _chuaRaDia.Add(moi);
            MoDoiHinh(_lib.Formations.IndexOf(moi));
        }

        void XoaDoiHinh()
        {
            if (!CoDoiHinhDangMo) return;
            var f = _lib.Formations[_iDoiHinh];
            string ten = TenHienThi(f);

            string khongSoatDuoc;
            var noi = TimNoiDung(f.Id, out khongSoatDuoc);

            // HỎI kể cả khi không ai dùng: một cú bấm nhầm xoá mất đội hình xếp cả buổi thì hoàn
            // tác cũng không cứu được (ngăn xếp hoàn tác là của MỘT đội hình, không phải của thư viện).
            string cauHoi = $"Xoá đội hình \"{ten}\" khỏi thư viện?\n\n";
            cauHoi += noi.Count == 0
                ? "Không thấy chỗ nào đang trỏ tới nó.\n"
                : $"ĐANG CÓ {noi.Count} chỗ trỏ tới đội hình này:\n"
                  + FormationLibraryEdit.TomTatNoiDung(noi, FormationLibraryEdit.SoChoKeRa)
                  + "\nXoá xong, những chỗ đó TRỎ VÀO KHOẢNG KHÔNG: bộ soát lỗi sẽ báo lỗi, và trong "
                  + "trận thì tướng lặng lẽ rơi về cách xếp quân cũ, mất luôn hệ số thưởng của đội hình.\n";
            cauHoi += khongSoatDuoc;
            cauHoi += "\nViệc xoá chỉ ra tới đĩa khi bạn bấm Lưu.";

            if (!EditorUtility.DisplayDialog("Xoá đội hình", cauHoi, "Xoá", "Thôi")) return;

            if (!FormationLibraryEdit.XoaTaiChiSo(_lib, _iDoiHinh)) return;
            _thuVienBan = true;
            _chuaRaDia.Remove(f);         // đã xoá khỏi thư viện thì cũng xoá khỏi sổ theo dõi

            // Dời sang cái kế bên chứ không văng về chỗ trống — xoá liền tay mấy cái là việc thường.
            int ke = Math.Min(_iDoiHinh, _lib.Formations.Count - 1);
            if (ke < 0) { _iDoiHinh = -1; _mh = null; _idNhap = ""; _loiSuaId = ""; }
            else MoDoiHinh(ke);
        }

        void ApDoiId()
        {
            if (!CoDoiHinhDangMo) return;
            string cu = _lib.Formations[_iDoiHinh].Id;
            string moi = (_idNhap ?? "").Trim();

            // Kiểm TRƯỚC khi hỏi: bắt người ta đọc "3 tướng đang trỏ tới đây" rồi mới báo "Id trùng"
            // là hai lời từ chối cho một cú bấm.
            if (!FormationLibraryEdit.IdDatDuoc(_lib, cu, moi, out _loiSuaId)) return;

            string khongSoatDuoc;
            var noi = TimNoiDung(cu, out khongSoatDuoc);
            if (noi.Count > 0 && !string.Equals(cu, moi, StringComparison.OrdinalIgnoreCase))
            {
                string cauHoi = $"Đổi Id \"{cu}\" thành \"{moi}\"?\n\n"
                    + $"ĐANG CÓ {noi.Count} chỗ gọi đội hình này bằng Id CŨ:\n"
                    + FormationLibraryEdit.TomTatNoiDung(noi, FormationLibraryEdit.SoChoKeRa)
                    + "\nCông cụ KHÔNG tự sửa những chỗ đó — đổi xong chúng sẽ THÀNH HỎNG (bộ soát lỗi "
                    + "báo ngay), và trong trận thì tướng lặng lẽ rơi về cách xếp quân cũ. Bạn phải tự "
                    + "sửa lại FormationId ở những chỗ trên.\n"
                    + khongSoatDuoc
                    + "\nViệc đổi chỉ ra tới đĩa khi bạn bấm Lưu.";
                if (!EditorUtility.DisplayDialog("Đổi Id đội hình", cauHoi, "Vẫn đổi", "Thôi")) return;
            }

            if (!FormationLibraryEdit.DoiId(_lib, cu, moi, out _loiSuaId)) return;

            // Mô hình cũng phải đổi theo: lần Lưu sau ghi đè ô này bằng `_mh.ToDto()`, không đổi ở
            // đây thì Id cũ quay về ngay khi lưu. Đi qua SetId để việc đó vào ngăn xếp hoàn tác.
            _mh.SetId(moi);
            _idNhap = moi;
            _thuVienBan = true;
        }

        /// <summary>Mọi chỗ đang trỏ tới một đội hình, đọc từ đĩa QUA <see cref="ConfigDocStore"/>
        /// (tab không được tự chạm đĩa) và soi bằng <see cref="FormationLibraryEdit"/>.
        /// <para><paramref name="khongSoatDuoc"/> là câu phải ghép vào hộp thoại khi có file không
        /// đọc nổi: đếm ra 0 chỗ trong lúc còn file chưa soát được thì con số 0 ấy là lời hứa suông,
        /// mà người dùng lại sắp dựa vào nó để bấm Xoá.</para></summary>
        List<string> TimNoiDung(string id, out string khongSoatDuoc)
        {
            List<string> hong;
            var cacFile = ConfigDocStore.DocMoiFileJson(_dir, out hong);
            khongSoatDuoc = hong.Count == 0
                ? ""
                : $"\n(CHÚ Ý: {hong.Count} file không đọc được nên KHÔNG soát được — "
                  + string.Join(", ", hong.ToArray()) + ")\n";
            return FormationLibraryEdit.TimNoiDungDoiHinh(cacFile, id);
        }

        // ── Cột trái: thư viện + phần đầu đội hình ───────────────────────────────

        void VeCotThuVien()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(CotTrai));
            EditorGUILayout.LabelField("Thư viện đội hình", EditorStyles.boldLabel);

            _cuonDS = EditorGUILayout.BeginScrollView(_cuonDS, GUILayout.Height(150f));
            for (int i = 0; i < _lib.Formations.Count; i++)
            {
                var f = _lib.Formations[i];
                bool dangMo = i == _iDoiHinh;
                string nhan = TenHienThi(f) + (dangMo && DoiHinhBan ? "  ●" : "");
                if (GUILayout.Toggle(dangMo, nhan, EditorStyles.miniButton) && !dangMo)
                    _xinMo = i;                    // đổi đội hình để CUỐI Draw mới làm
            }
            EditorGUILayout.EndScrollView();

            VeNutThuVien();

            if (_choXem != null)
            {
                EditorGUILayout.HelpBox(
                    "Khay soát lỗi trỏ tới:\n" + _choXem.Path + "\n" + _choXem.Message
                    + (DoiHinhBan ? "\n\n(còn thay đổi chưa lưu nên chưa tự nhảy sang — lưu hoặc hoàn tác rồi bấm lại dòng lỗi)" : ""),
                    MessageType.Info);
            }

            if (_mh != null)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Đội hình đang mở", EditorStyles.boldLabel);
                var spec = ConfigSchema.Get("formation");

                VeOSuaId(spec);

                EditorGUI.BeginChangeCheck();
                string ten = EditorGUILayout.TextField(Nhan(spec, "Name"), _mh.Name ?? "");
                if (EditorGUI.EndChangeCheck()) _mh.SetName(ten);

                EditorGUI.BeginChangeCheck();
                string mo_ta = EditorGUILayout.TextField(Nhan(spec, "Desc"), _mh.Desc ?? "");
                if (EditorGUI.EndChangeCheck()) _mh.SetDesc(mo_ta);

                // Bốn hệ số thưởng: TÊN lấy từ mô hình, NHÃN và chú giải lấy từ bảng mô tả.
                foreach (var truong in FormationEditModel.MultFieldNames)
                {
                    EditorGUI.BeginChangeCheck();
                    double v = EditorGUILayout.DoubleField(Nhan(spec, truong), _mh.GetMult(truong));
                    if (EditorGUI.EndChangeCheck()) _mh.SetMult(truong, v);
                }
            }

            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// Khung XUNG ĐỘT: bản sửa dở giữ được qua lần biên dịch lại, nhưng file trên đĩa đã bị đổi
        /// từ bên ngoài trong lúc đó. Hiện RÕ hai đường và để người dùng chọn — công cụ không được
        /// tự quyết hộ, vì cả hai đường đều xoá việc của một bên.
        /// <para>Đang hiện khung này thì thứ trên màn hình là BẢN TRÊN ĐĨA (đường an toàn), còn bản
        /// sửa dở nằm chờ trong <see cref="_phienXungDot"/> chứ không bị vứt.</para></summary>
        void VeKhungXungDot()
        {
            if (_phienXungDot == null) return;

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                "XUNG ĐỘT: trong lúc Unity biên dịch lại, file formations.json trên đĩa đã bị SỬA TỪ BÊN "
                + "NGOÀI (server ghi đè, git checkout, hay ai đó mở cùng dự án).\n\n"
                + $"• Bản TRÊN ĐĨA: {(_lib == null ? 0 : _lib.Formations.Count)} đội hình — đang hiện trên màn hình.\n"
                + $"• Bản SỬA DỞ của bạn: {_phienXungDot.ThuVien.Formations.Count} đội hình — đã giữ lại, CHƯA mất.\n\n"
                + "Công cụ KHÔNG tự chọn hộ: đường nào cũng bỏ đi việc của một bên.",
                MessageType.Warning);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Giữ bản trên đĩa",
                    "Bỏ bản sửa dở, dùng thứ đang có trên đĩa."), GUILayout.Width(150f)))
                _xinLenh = Lenh.GiuBanDia;
            if (GUILayout.Button(new GUIContent("Dùng lại bản sửa dở của tôi",
                    "Khôi phục thư viện bạn đang sửa. Lần bấm Lưu tới sẽ ĐÈ lên bản trên đĩa."),
                    GUILayout.Width(220f)))
                _xinLenh = Lenh.DungBanSuaDo;
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Hàng nút của thư viện. Không có nó thì cột này chỉ để NGẮM: không tạo được đội
        /// hình mới, không nhân bản, không xoá — mà "linh động nhiều dạng đội hình" mới là thứ cả
        /// công cụ này sinh ra để phục vụ.</summary>
        void VeNutThuVien()
        {
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(new GUIContent("+ Thêm mới",
                    "Tạo một đội hình mới (sinh sẵn Id chưa ai dùng và 3 ô một hàng để kéo thả ngay) "
                    + "rồi mở luôn nó.")))
                _xinLenh = Lenh.Them;

            // Hai nút sau cần MỘT đội hình đang mở để mà nhân bản / xoá.
            using (new EditorGUI.DisabledScope(!CoDoiHinhDangMo))
            {
                if (GUILayout.Button(new GUIContent("Nhân bản",
                        "Chép TOÀN BỘ đội hình đang mở sang một bản mới (Id mới, nằm ngay dưới bản gốc).")))
                    _xinLenh = Lenh.NhanBan;

                if (GUILayout.Button(new GUIContent("Xoá",
                        "Xoá đội hình đang mở khỏi thư viện. Sẽ hỏi lại, và nói rõ có bao nhiêu chỗ "
                        + "đang trỏ tới nó.")))
                    _xinLenh = Lenh.Xoa;
            }

            EditorGUILayout.EndHorizontal();
        }

        /// <summary>
        /// Ô sửa <c>Id</c>. Khác ba ô chữ còn lại ở chỗ nó KHÔNG ghi thẳng mỗi phím gõ: Id là KHOÁ
        /// mà tướng trỏ tới, đổi nó có thể làm hỏng chỗ khác, nên phải gõ xong rồi bấm — có vậy mới
        /// hỏi lại được một câu tử tế thay vì bật hộp thoại theo từng ký tự.
        /// </summary>
        void VeOSuaId(TypeSpec spec)
        {
            EditorGUILayout.BeginHorizontal();
            _idNhap = EditorGUILayout.TextField(Nhan(spec, "Id"), _idNhap ?? "");

            // Nút LUÔN được vẽ, chỉ xám đi khi chưa có gì để áp — làm mờ thì không đổi số ô vẽ ra.
            bool doi = !string.Equals((_idNhap ?? "").Trim(), _mh.Id ?? "", StringComparison.Ordinal);
            using (new EditorGUI.DisabledScope(!doi))
                if (GUILayout.Button(new GUIContent("Đổi", "Áp Id vừa gõ (kiểm trùng, và cảnh báo nếu "
                                                    + "đang có tướng trỏ tới Id cũ)."), GUILayout.Width(44f)))
                    _xinLenh = Lenh.DoiId;
            EditorGUILayout.EndHorizontal();

            // SỐ Ô VẼ RA KHÔNG ĐƯỢC ĐỔI giữa các sự kiện trong CÙNG một frame. `doi` thì đổi ngay
            // giữa frame — ô nhập ở trên trả về giá trị MỚI ngay trong sự kiện phím gõ, sau khi
            // IMGUI đã đo xong bố cục ở sự kiện Layout. Quyết định "vẽ mấy khung" ngay tại đây là
            // đúng công thức của lỗi "Getting control N's position in a group with only N controls",
            // và IMGUI bỏ dở cả lần vẽ đó. Vì vậy: CHỐT lựa chọn ở sự kiện Layout rồi bám theo.
            if (Event.current.type == EventType.Layout)
                _khungNhacId = !string.IsNullOrEmpty(_loiSuaId) ? 1 : (doi ? 2 : 0);

            if (_khungNhacId == 1)
                EditorGUILayout.HelpBox(string.IsNullOrEmpty(_loiSuaId) ? " " : _loiSuaId, MessageType.Error);
            else if (_khungNhacId == 2)
                EditorGUILayout.HelpBox("Id mới chỉ được áp khi bấm nút \"Đổi\".", MessageType.None);
        }

        bool CoDoiHinhDangMo => _lib != null && _mh != null
                             && _iDoiHinh >= 0 && _iDoiHinh < _lib.Formations.Count;

        // ── Cột giữa: SÂN XẾP ────────────────────────────────────────────────────

        void VeCotSan()
        {
            EditorGUILayout.BeginVertical();

            Rect san = GUILayoutUtility.GetRect(320f, 100000f, CaoSan, CaoSan);
            if (Event.current.type == EventType.Repaint) VeSan(san);
            XuLyChuot(san);
            XuLyPhim();

            EditorGUILayout.LabelField(
                "Kéo ô để xếp · bám lưới 0.5 · giữ Alt để nhả tự do · bấm đúp chỗ trống để thêm ô · Delete để xoá",
                EditorStyles.miniLabel);

            EditorGUILayout.EndVertical();
        }

        void VeSan(Rect san)
        {
            EditorGUI.DrawRect(san, new Color(0.16f, 0.17f, 0.19f));
            VeLuoi(san);
            VeMuiTenHuongDich(san);

            if (_mh == null) return;

            // 1) Bóng MỜ của thế CÒN LẠI, vẽ trước để nằm dưới — nó là "ô này sẽ đi tới đâu",
            //    không phải một ô thật, nên không được che ô thật.
            bool theKhac = !_mh.TheChien;
            for (int i = 0; i < _mh.Cells.Count; i++)
            {
                var c = _mh.Cells[i];
                Vector2 nay = ToaDo(san, c, _mh.TheChien);
                Vector2 kia = ToaDo(san, c, theKhac);
                if ((nay - kia).sqrMagnitude < 1f) continue;      // đứng yên giữa hai thế: không có gì để chỉ
                VeDuongChamCham(nay, kia, new Color(1f, 1f, 1f, 0.35f));
                VeMotO(san, c, kia, 0.30f, false);
            }

            // 2) Ô THẬT ở thế đang xem.
            for (int i = 0; i < _mh.Cells.Count; i++)
                VeMotO(san, _mh.Cells[i], ToaDo(san, _mh.Cells[i], _mh.TheChien), 1f, i == _mh.Selected);
        }

        void VeMotO(Rect san, FormationCellDto c, Vector2 tam, float mo, bool dangChon)
        {
            float canh = _pxDonVi * CanhO;
            var o = new Rect(tam.x - canh * 0.5f, tam.y - canh * 0.5f, canh, canh);

            var mau = MauBinhChung(c.Troop);
            mau.a *= mo;
            EditorGUI.DrawRect(o, mau);

            if (c.Neo)      // ô neo = đứng chết một chỗ: viền đứt nhắc người đọc nó không dồn theo hàng
                VeVien(o, new Color(1f, 0.85f, 0.3f, 0.75f * mo), 1f);

            if (dangChon)
            {
                VeVien(new Rect(o.x - 2f, o.y - 2f, o.width + 4f, o.height + 4f), new Color(1f, 0.95f, 0.4f), 2f);
                VeVien(new Rect(o.x - 4f, o.y - 4f, o.width + 8f, o.height + 8f), new Color(0f, 0f, 0f, 0.5f), 1f);
            }

            if (mo < 0.9f) return;                 // bóng mờ không cần chữ, chỉ tổ rối mắt
            var kieu = KieuChuO;
            kieu.normal.textColor = new Color(1f, 1f, 1f, 0.95f);
            GUI.Label(o, VietTat(c.Troop) + "\n" + c.Row, kieu);
        }

        /// <summary>Lưới nhạt: vạch mảnh mỗi <see cref="FormationEditModel.GridStep"/>, vạch đậm mỗi
        /// đơn vị, và hai trục gốc rõ hẳn — TRỤC GIỮA (X = 0) với VẠCH HÀNG (Y = 0, tức chỗ đứng
        /// chuẩn của hàng, mọi Y đều là độ lệch so với nó).</summary>
        void VeLuoi(Rect san)
        {
            Vector2 goc = Goc(san);
            var mauManh = new Color(1f, 1f, 1f, 0.05f);
            var mauDam = new Color(1f, 1f, 1f, 0.11f);
            float buoc = FormationEditModel.GridStep * _pxDonVi;

            for (int k = Mathf.CeilToInt((san.xMin - goc.x) / buoc); k * buoc + goc.x <= san.xMax; k++)
            {
                float x = goc.x + k * buoc;
                EditorGUI.DrawRect(new Rect(x, san.yMin, 1f, san.height), k % 2 == 0 ? mauDam : mauManh);
            }
            for (int k = Mathf.CeilToInt((san.yMin - goc.y) / buoc); k * buoc + goc.y <= san.yMax; k++)
            {
                float y = goc.y + k * buoc;
                EditorGUI.DrawRect(new Rect(san.xMin, y, san.width, 1f), k % 2 == 0 ? mauDam : mauManh);
            }

            EditorGUI.DrawRect(new Rect(goc.x, san.yMin, 1f, san.height), new Color(1f, 1f, 1f, 0.28f));
            EditorGUI.DrawRect(new Rect(san.xMin, goc.y, san.width, 1f), new Color(0.45f, 0.85f, 1f, 0.4f));
            GUI.Label(new Rect(san.xMin + 4f, goc.y + 2f, 160f, 16f), "vạch hàng (Y = 0)", KieuChuNhat);
        }

        /// <summary>
        /// Mũi tên "↑ hướng địch", vẽ CỐ ĐỊNH ở mép trái sân. Thiếu nó là người dùng nhầm dấu Y —
        /// khai Y dương tưởng là xông lên, hoá ra lùi lại, và trận đánh sai mà không ai hiểu vì sao.
        /// </summary>
        void VeMuiTenHuongDich(Rect san)
        {
            float x = san.xMin + 26f, dinh = san.yMin + 14f, day = san.yMin + 78f;
            var mau = new Color(1f, 0.45f, 0.4f, 0.95f);

            EditorGUI.DrawRect(new Rect(san.xMin + 4f, san.yMin + 4f, 46f, 108f), new Color(0f, 0f, 0f, 0.35f));
            EditorGUI.DrawRect(new Rect(x - 1.5f, dinh + 14f, 3f, day - dinh - 14f), mau);
            for (int i = 0; i < 14; i++)      // đầu mũi tên: các vạch ngang thu dần về đỉnh
                EditorGUI.DrawRect(new Rect(x - i * 0.8f, dinh + i, Mathf.Max(1f, i * 1.6f), 1f), mau);

            GUI.Label(new Rect(san.xMin + 4f, day + 4f, 46f, 30f), "hướng\nđịch", KieuChuNhat);
        }

        // ── Cột phải: ô đang chọn ────────────────────────────────────────────────
        //
        //  Nhãn và danh sách chọn lấy NGUYÊN từ bảng mô tả `ConfigSchema.Get("cell")`; ở đây không
        //  khai lại một chữ nào. Mọi lần ghi đi qua các hàm đặt của mô hình — gõ thẳng vào
        //  `Cells[i]` thì ô đổi thật nhưng cờ "chưa lưu" không bật, và đóng cửa sổ là mất trắng.

        void VeCotO()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(CotPhai));
            EditorGUILayout.LabelField("Ô đang chọn", EditorStyles.boldLabel);

            if (_mh == null || _mh.Selected < 0 || _mh.Selected >= _mh.Cells.Count)
            {
                EditorGUILayout.HelpBox("Chưa chọn ô nào — bấm vào một ô trên sân, hoặc bấm \"+ Ô\" ở dưới.",
                                        MessageType.None);
                EditorGUILayout.EndVertical();
                return;
            }

            var c = _mh.Cells[_mh.Selected];
            var spec = ConfigSchema.Get("cell");
            _cuonPhai = EditorGUILayout.BeginScrollView(_cuonPhai);

            EditorGUILayout.LabelField($"ô #{_mh.Selected} / {_mh.Cells.Count}", EditorStyles.miniLabel);

            OSo(spec, "X", c.X);
            OSo(spec, "Y", c.Y);
            OSoBoTrongDuoc(spec, "EX", c.EX, c.X);
            OSoBoTrongDuoc(spec, "EY", c.EY, c.Y);
            ONguyen(spec, "Row", c.Row);
            ODungSai(spec, "Neo", c.Neo);
            OChon(spec, "Troop", c.Troop);
            OChu(spec, "VisualId", c.VisualId);
            OSo(spec, "Scale", c.Scale);
            ONguyen(spec, "SpriteCols", c.SpriteCols);
            ONguyen(spec, "SpriteRows", c.SpriteRows);
            OSo(spec, "Weight", c.Weight);

            EditorGUILayout.Space(6f);
            if (GUILayout.Button("Xoá ô này")) _mh.RemoveSelected();

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        void OSo(TypeSpec spec, string ten, float dangCo)
        {
            EditorGUI.BeginChangeCheck();
            float v = EditorGUILayout.FloatField(Nhan(spec, ten), dangCo);
            // Chỉ ghi khi IMGUI báo NGƯỜI DÙNG vừa đổi. Ô nhập số round-trip qua chuỗi mỗi frame,
            // gán vô điều kiện là có ngày cửa sổ tự báo "chưa lưu" dù chưa ai chạm vào gì.
            if (EditorGUI.EndChangeCheck()) _mh.SetCellNumber(ten, v);
        }

        /// <summary>EX/EY: hai trường DUY NHẤT của ô bỏ trống được (bỏ trống = đứng nguyên chỗ thế chờ).
        /// Vẽ một công tắc "khai riêng" chứ không để người dùng đoán, vì gõ 0 KHÔNG phải là bỏ trống —
        /// 0 là một chỗ đứng thật, ngay trên trục giữa.</summary>
        void OSoBoTrongDuoc(TypeSpec spec, string ten, float? dangCo, float roiVe)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            bool khai = EditorGUILayout.Toggle(dangCo.HasValue, GUILayout.Width(16f));
            if (EditorGUI.EndChangeCheck())
            {
                if (khai) _mh.SetCellNumber(ten, roiVe);      // bật lên thì lấy luôn chỗ đang đứng
                else _mh.ClearCellNumber(ten);
            }

            using (new EditorGUI.DisabledScope(!dangCo.HasValue))
            {
                EditorGUI.BeginChangeCheck();
                float v = EditorGUILayout.FloatField(Nhan(spec, ten), dangCo ?? roiVe);
                if (EditorGUI.EndChangeCheck()) _mh.SetCellNumber(ten, v);
            }
            EditorGUILayout.EndHorizontal();
        }

        void ONguyen(TypeSpec spec, string ten, int dangCo)
        {
            EditorGUI.BeginChangeCheck();
            int v = EditorGUILayout.IntField(Nhan(spec, ten), dangCo);
            if (EditorGUI.EndChangeCheck()) _mh.SetCellInt(ten, v);
        }

        void ODungSai(TypeSpec spec, string ten, bool dangCo)
        {
            EditorGUI.BeginChangeCheck();
            bool v = EditorGUILayout.Toggle(Nhan(spec, ten), dangCo);
            if (EditorGUI.EndChangeCheck()) _mh.SetCellBool(ten, v);
        }

        void OChu(TypeSpec spec, string ten, string dangCo)
        {
            EditorGUI.BeginChangeCheck();
            string v = EditorGUILayout.TextField(Nhan(spec, ten), dangCo ?? "");
            if (EditorGUI.EndChangeCheck()) _mh.SetCellText(ten, v);
        }

        /// <summary>Danh sách chọn dựng từ <c>FieldSpec.Allowed</c> của bảng mô tả — KHÔNG khai lại
        /// năm binh chủng ở đây (bẫy kinh điển: bộ binh là "ThuongBinh", không có "BoBinh").
        /// <para>Giá trị đang có mà KHÔNG nằm trong danh sách (ai đó gõ tay sai trong file) thì được
        /// GHÉP THÊM vào cuối kèm dấu ⚠ chứ không lặng lẽ nắn về "(mặc định)" — nắn im lặng là đúng
        /// căn bệnh mà bộ soát lỗi của dự án này sinh ra để chữa.</para></summary>
        void OChon(TypeSpec spec, string ten, string dangCo)
        {
            var f = spec == null ? null : spec.Field(ten);
            var cho_phep = f != null && f.Allowed != null ? f.Allowed : new string[0];

            var muc = new List<string> { "(mặc định: " + (f == null ? "" : f.Default) + ")" };
            muc.AddRange(cho_phep);

            int i = 0;
            if (!string.IsNullOrEmpty(dangCo))
            {
                i = -1;
                for (int k = 0; k < cho_phep.Length; k++)
                    if (string.Equals(cho_phep[k], dangCo, StringComparison.OrdinalIgnoreCase)) i = k + 1;
                if (i < 0) { muc.Add("⚠ " + dangCo + " (không hợp lệ)"); i = muc.Count - 1; }
            }

            EditorGUI.BeginChangeCheck();
            int moi = EditorGUILayout.Popup(Nhan(spec, ten), i, muc.ToArray());
            if (!EditorGUI.EndChangeCheck() || moi == i) return;
            _mh.SetCellText(ten, moi == 0 || moi > cho_phep.Length ? "" : cho_phep[moi - 1]);
        }

        /// <summary>Nhãn = TÊN KHOÁ JSON (người dùng còn sửa file bằng tay, thấy đúng tên khoá là tra
        /// được ngay), chú giải = nguyên văn mô tả tiếng Việt trong bảng. Bảng là nguồn duy nhất —
        /// chép chữ sang đây là tạo bản thứ hai, và bản lệch bao giờ cũng là bản người dùng tin nhầm.</summary>
        static GUIContent Nhan(TypeSpec spec, string ten)
        {
            var f = spec == null ? null : spec.Field(ten);
            if (f == null) return new GUIContent(ten, "(trường này không có trong bảng mô tả)");
            string chu = f.Desc;
            if (!string.IsNullOrEmpty(f.Default)) chu += "\n\nMặc định: " + f.Default;
            return new GUIContent(f.Name, chu);
        }

        // ── Thanh dưới ───────────────────────────────────────────────────────────

        void VeThanhDuoi()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

            using (new EditorGUI.DisabledScope(_mh == null))
            {
                int the = _mh != null && _mh.TheChien ? 1 : 0;
                int moi = GUILayout.Toolbar(the, new[] { "Thế chờ", "Thế chiến" }, GUILayout.Width(170f));
                if (_mh != null && moi != the) _mh.TheChien = moi == 1;

                GUILayout.Space(10f);

                GUILayout.Label("hàng", GUILayout.Width(32f));
                _hangMoi = EditorGUILayout.IntField(_hangMoi, GUILayout.Width(36f));
                if (GUILayout.Button("+ Ô", GUILayout.Width(46f)) && _mh != null)
                    // Ô mới rơi vào GỐC sân, đã bám lưới — mô hình không tự bám, nơi gọi phải gọi Snap.
                    _mh.AddCell(FormationEditModel.Snap(0f), FormationEditModel.Snap(0f), _hangMoi);

                if (GUILayout.Button("Đối xứng ngang", GUILayout.Width(120f)) && _mh != null)
                    _mh.MirrorHorizontal();

                if (GUILayout.Button("Dàn đều", GUILayout.Width(80f)) && _mh != null)
                    _mh.SpreadEvenly();

                using (new EditorGUI.DisabledScope(_mh == null || !_mh.CanUndo))
                    if (GUILayout.Button("Hoàn tác", GUILayout.Width(80f)) && _mh != null)
                        _mh.Undo();

                using (new EditorGUI.DisabledScope(!Dirty))
                    if (GUILayout.Button("Lưu", GUILayout.Width(60f)))
                    {
                        string loi;
                        _loiLuu = Save(out loi) ? "" : loi;
                    }
            }

            if (GUILayout.Button(new GUIContent("Nạp lại từ đĩa",
                    "Vứt bản đang xếp và đọc lại formations.json. Sẽ hỏi nếu còn thay đổi chưa lưu."),
                    GUILayout.Width(110f)))
                _xinLenh = Lenh.NapLai;

            GUILayout.FlexibleSpace();
            GUILayout.Label("thu phóng", GUILayout.Width(60f));
            _pxDonVi = GUILayout.HorizontalSlider(_pxDonVi, PxMin, PxMax, GUILayout.Width(110f));

            EditorGUILayout.EndHorizontal();
        }

        // ── Chuột & bàn phím ─────────────────────────────────────────────────────

        void XuLyChuot(Rect san)
        {
            if (_mh == null) return;
            var e = Event.current;

            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button != 0 || !san.Contains(e.mousePosition)) break;
                    int trung = ODuoiChuot(san, e.mousePosition);
                    _mh.Selected = trung;
                    if (trung >= 0)
                    {
                        // Nhớ ĐỘ LỆCH giữa con trỏ và tâm ô, nếu không thì ô nhảy giật một cái ngay
                        // khi bắt đầu kéo.
                        _lechKeo = e.mousePosition - ToaDo(san, _mh.Cells[trung], _mh.TheChien);
                        _dangKeo = true;
                        _idKeo = GUIUtility.GetControlID(FocusType.Passive);
                        GUIUtility.hotControl = _idKeo;
                    }
                    else if (e.clickCount == 2)
                    {
                        Vector2 s = ManHinhSangSan(san, e.mousePosition);
                        _mh.AddCell(FormationEditModel.Snap(s.x), FormationEditModel.Snap(s.y), _hangMoi);
                    }
                    GUIUtility.keyboardControl = 0;      // rời ô nhập chữ để phím Delete về tay sân
                    e.Use();
                    break;

                case EventType.MouseDrag:
                    if (!_dangKeo) break;
                    Vector2 dich = ManHinhSangSan(san, e.mousePosition - _lechKeo);
                    bool tuDo = e.alt;               // giữ Alt = nhả lưới, đặt đâu đúng đó
                    // Bám lưới NGAY TẠI ĐÂY rồi vẫn truyền snap = !alt: mô hình so float bằng '=='
                    // để quyết định "có làm bẩn không", nên giá trị vào mô hình phải LÀ giá trị đã
                    // qua lưới, không phải một con số suýt bằng. Bám hai lần là vô hại (Snap luỹ đẳng).
                    float x = tuDo ? dich.x : FormationEditModel.Snap(dich.x);
                    float y = tuDo ? dich.y : FormationEditModel.Snap(dich.y);
                    _mh.MoveSelected(x, y, !tuDo);
                    e.Use();
                    break;

                case EventType.MouseUp:
                    if (!_dangKeo) break;
                    _dangKeo = false;
                    if (GUIUtility.hotControl == _idKeo) GUIUtility.hotControl = 0;
                    e.Use();
                    break;
            }
        }

        /// <summary>Phím riêng của SÂN. Ctrl+Z không nằm ở đây mà ở cửa sổ (<see cref="HoanTac"/>) —
        /// một phím tắt phải làm cùng một việc ở mọi tab, không thì người dùng phải nhớ tab nào có
        /// và tab nào không.</summary>
        void XuLyPhim()
        {
            if (_mh == null) return;
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            // Đang gõ trong một ô nhập thì phím là của ô nhập đó, không phải của sân.
            if (GUIUtility.keyboardControl != 0) return;

            if (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace)
            {
                _mh.RemoveSelected();
                e.Use();
            }
        }

        /// <summary>Ô nằm dưới con trỏ, xét từ ô VẼ SAU CÙNG trở về trước — ô nằm trên che ô nằm
        /// dưới thì bấm cũng phải trúng ô nằm trên. -1 = chỗ trống.</summary>
        int ODuoiChuot(Rect san, Vector2 chuot)
        {
            float nua = _pxDonVi * CanhO * 0.5f;
            for (int i = _mh.Cells.Count - 1; i >= 0; i--)
            {
                Vector2 tam = ToaDo(san, _mh.Cells[i], _mh.TheChien);
                if (Mathf.Abs(chuot.x - tam.x) <= nua && Mathf.Abs(chuot.y - tam.y) <= nua) return i;
            }
            return -1;
        }

        // ── Đổi toạ độ SÂN ⇄ MÀN HÌNH ────────────────────────────────────────────
        //
        //  Đây là phép toán DUY NHẤT được phép sống trong tab: nó chỉ nói "một đơn vị sân dài bao
        //  nhiêu điểm ảnh", không mang một luật đội hình nào.

        /// <summary>Gốc sân trên màn hình. Đặt vạch hàng ở 62% chiều cao chứ không phải chính giữa:
        /// Y ÂM (về phía địch) là hướng người dùng kéo quân nhiều nhất, nên chừa chỗ rộng PHÍA TRÊN.</summary>
        static Vector2 Goc(Rect san) => new Vector2(san.center.x, san.yMin + san.height * 0.62f);

        /// <summary>Sân → màn hình. Y CỘNG thẳng, không lật dấu: trục màn hình hướng XUỐNG, nên Y âm
        /// (về phía địch) tự khắc rơi LÊN TRÊN — đúng quy ước, và không chỗ nào khác được bù dấu lại.</summary>
        Vector2 SanSangManHinh(Rect san, float x, float y)
            => new Vector2(Goc(san).x + x * _pxDonVi, Goc(san).y + y * _pxDonVi);

        Vector2 ManHinhSangSan(Rect san, Vector2 p)
            => new Vector2((p.x - Goc(san).x) / _pxDonVi, (p.y - Goc(san).y) / _pxDonVi);

        /// <summary>Chỗ đứng của một ô ở một thế, trên màn hình. Luật "EX chưa khai thì rơi về X"
        /// hỏi thẳng mô hình chứ tab KHÔNG tự viết lại.</summary>
        Vector2 ToaDo(Rect san, FormationCellDto c, bool theChien)
            => SanSangManHinh(san, FormationEditModel.ToaDoX(c, theChien),
                                   FormationEditModel.ToaDoY(c, theChien));

        // ── Nạp / mở ─────────────────────────────────────────────────────────────

        /// <summary>Đọc thư viện nếu chưa đọc, hoặc nếu file trên đĩa vừa bị người khác sửa.
        /// <para>Đọc MỘT LẦN rồi thôi là chưa đủ: chạy <c>genformations</c> hay <c>git checkout</c>
        /// ở cửa sổ bên cạnh xong quay lại đây, tab vẫn bày ra bản cũ như không có gì xảy ra. Đang
        /// có sửa đổi chưa lưu thì KHÔNG tự nạp lại — chỉ kêu lên, vì nạp lại là xoá việc của người
        /// dùng để đổi lấy việc của người khác.</para></summary>
        void NapNeuCan(string dir)
        {
            if (_daThuNap && string.Equals(_dir, dir, StringComparison.Ordinal))
            {
                if (_theoDoi.DaDoi(_dir, FormationLoader.FileName, _dauFileLucNap) == null) return;
                if (Dirty)
                {
                    _canhBaoNgoai = TheoDoiFile.CauCanhBao(FormationLoader.FileName);
                    return;
                }
            }
            _dir = dir;
            _daThuNap = true;                    // nạp hỏng thì ĐỪNG thử lại mỗi frame — đó là đọc đĩa 60 lần/giây
            _iDoiHinh = -1;
            _mh = null;
            _loiLuu = "";
            _canhBaoNgoai = null;
            _thuVienBan = false;                 // vừa đọc từ đĩa: RAM và đĩa đang bằng nhau
            _chuaRaDia.Clear();
            _phienXungDot = null;
            _lib = ConfigDocStore.ReadFormations(dir, out _loiNap);
            // Chụp dấu NGAY SAU khi đọc, để lần khôi phục sau còn biết file có bị ai đụng vào không.
            _dauFileLucNap = ConfigDocStore.DauFile(dir, FormationLoader.FileName);
            _theoDoi.DatLai();
            if (_lib != null && _lib.Formations.Count > 0) MoDoiHinh(0);
            ApPhienDaCat();          // đè lên đội hình mặc định ở trên nếu có việc đang làm dở
        }

        void MoDoiHinh(int i)
        {
            if (_lib == null || i < 0 || i >= _lib.Formations.Count) return;
            _iDoiHinh = i;
            _mh = FormationEditModel.Open(_lib.Formations[i]);
            _loiLuu = "";
            DongBoOSuaId();
        }

        /// <summary>Kéo bản nháp Id về đúng Id của đội hình đang mở. Gọi mỗi lần đổi đội hình —
        /// để lại bản nháp cũ thì nút "Đổi" đứng sáng sẵn và một cú bấm là đổi Id của NHẦM đội hình.</summary>
        void DongBoOSuaId()
        {
            _idNhap = _mh == null ? "" : (_mh.Id ?? "");
            _loiSuaId = "";
        }

        /// <summary>Vứt tất cả và đọc lại file. Đường thoát khi ai đó vừa sửa formations.json từ bên
        /// ngoài — và cũng là cách bỏ hết thay đổi chưa lưu mà không phải đóng cửa sổ.
        /// <para>Hỏi về CẢ THƯ VIỆN chứ không riêng đội hình đang mở: nạp lại xoá sạch cả hai, khác
        /// hẳn việc chỉ chuyển sang đội hình khác.</para></summary>
        void NapLaiTuDia()
        {
            if (Dirty && !EditorUtility.DisplayDialog("Nạp lại từ đĩa",
                    "Còn thay đổi chưa ghi ra đĩa. Nạp lại là BỎ HẲN chúng và lấy bản đang nằm trong "
                    + "formations.json.", "Bỏ và nạp lại", "Thôi"))
                return;

            _daThuNap = false;          // đọc lại ở đầu lần vẽ sau
            _canhBaoNgoai = null;
            _canhBaoPhien = null;
        }

        /// <summary>Hỏi trước khi bỏ đội hình đang sửa dở. Chuyển tab mà mất im lặng công vừa xếp là
        /// đúng loại lỗi người dùng chỉ phát hiện ra sau khi đã quá muộn.</summary>
        bool DuocPhepRoiDoiHinh()
        {
            // Chỉ hỏi về ĐỘI HÌNH ĐANG MỞ: phần thư viện (vừa thêm/xoá) không mất khi rời đội hình,
            // nó vẫn nằm trong _lib và vẫn bật cờ bẩn — hỏi ở đây là hỏi thừa.
            if (!DoiHinhBan) return true;
            int chon = EditorUtility.DisplayDialogComplex(
                "Còn thay đổi chưa lưu",
                $"Đội hình \"{TenHienThi(_lib.Formations[_iDoiHinh])}\" còn thay đổi chưa ghi ra đĩa.",
                "Lưu rồi chuyển", "Ở lại", "Bỏ thay đổi");

            if (chon == 1) return false;
            if (chon != 0) return true;                 // 2 = bỏ thay đổi

            string loi;
            if (Save(out loi)) return true;
            _loiLuu = loi;                              // lưu hỏng thì Ở LẠI, không được nuốt mất thay đổi
            return false;
        }

        // ── Mấy hàm vặt ──────────────────────────────────────────────────────────

        static string TenHienThi(FormationDto f)
        {
            if (f == null) return "(rỗng)";
            if (!string.IsNullOrEmpty(f.Name) && !string.Equals(f.Name, f.Id, StringComparison.Ordinal))
                return f.Name + "  ·  " + f.Id;
            return string.IsNullOrEmpty(f.Id) ? "(chưa có Id)" : f.Id;
        }

        /// <summary>Số trong ngoặc ngay sau <paramref name="khoa"/>, vd "Cells[" trong
        /// "Formations[2](muiten).Cells[3].Troop" → 3. -1 nếu không có.</summary>
        static int ChiSoTrong(string duong, string khoa)
        {
            if (string.IsNullOrEmpty(duong)) return -1;
            int i = duong.IndexOf(khoa, StringComparison.Ordinal);
            if (i < 0) return -1;
            int j = duong.IndexOf(']', i);
            if (j < 0) return -1;
            int n;
            return int.TryParse(duong.Substring(i + khoa.Length, j - i - khoa.Length), out n) ? n : -1;
        }

        /// <summary>Màu ô theo binh chủng, tra bằng CHỈ SỐ của <see cref="NhanBinhChung"/> — cùng thứ
        /// tự với bảng chữ viết tắt, nên hai bảng không thể lệch nhau mà không thấy.</summary>
        static readonly Color[] MauTheoChiSo =
        {
            new Color(0.85f, 0.45f, 0.20f, 0.95f),   // KyBinh    — cam
            new Color(0.25f, 0.50f, 0.80f, 0.95f),   // ThuongBinh— xanh dương
            new Color(0.30f, 0.65f, 0.35f, 0.95f),   // CungBinh  — xanh lá
            new Color(0.55f, 0.40f, 0.75f, 0.95f),   // ChienXa   — tím
            new Color(0.80f, 0.70f, 0.25f, 0.95f),   // MuuSi     — vàng
        };

        static readonly Color MauChuaKhai = new Color(0.42f, 0.45f, 0.50f, 0.95f);
        static readonly Color MauLa = new Color(0.80f, 0.20f, 0.25f, 0.95f);

        static bool _daKeuLechBang;

        /// <summary>Viết tắt hai chữ để vẽ lên ô. Bảng nằm ở <see cref="NhanBinhChung"/> (thuần C#)
        /// chứ không ở đây, để <c>dotnet test</c> đối chiếu được nó với bảng mô tả — thêm binh chủng
        /// thứ sáu mà quên khai nhãn thì bộ test ĐỎ, chứ không phải người dùng phát hiện qua một ô
        /// màu đỏ khó hiểu.</summary>
        static string VietTat(string troop) => NhanBinhChung.VietTat(troop);

        static Color MauBinhChung(string troop)
        {
            // Bảng màu sống trong Unity nên không test được; bù lại nó tự soi mình mỗi lần vẽ.
            if (!_daKeuLechBang && MauTheoChiSo.Length != NhanBinhChung.SoBinhChungCoNhan)
            {
                _daKeuLechBang = true;
                Debug.LogError($"[CTXD] bảng màu binh chủng của tab có {MauTheoChiSo.Length} mục nhưng "
                             + $"NhanBinhChung có {NhanBinhChung.SoBinhChungCoNhan} — binh chủng thiếu màu "
                             + "sẽ hiện ĐỎ như gõ sai. Bổ sung màu trong TabFormation.MauTheoChiSo.");
            }

            if (string.IsNullOrEmpty(troop)) return MauChuaKhai;
            int i = NhanBinhChung.ChiSo(troop);
            // Tên lạ HOẶC tên đúng mà thiếu màu: cùng một đường — ĐỎ, để đập vào mắt.
            return i < 0 || i >= MauTheoChiSo.Length ? MauLa : MauTheoChiSo[i];
        }

        void VeVien(Rect r, Color mau, float day)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, day), mau);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - day, r.width, day), mau);
            EditorGUI.DrawRect(new Rect(r.x, r.y, day, r.height), mau);
            EditorGUI.DrawRect(new Rect(r.xMax - day, r.y, day, r.height), mau);
        }

        /// <summary>Đường chấm chấm nối hai thế. Ghép bằng các chấm vuông nhỏ chứ không dùng
        /// <c>Handles</c>: <c>EditorGUI.DrawRect</c> là thứ chắc chắn vẽ được ở mọi ngữ cảnh IMGUI.</summary>
        void VeDuongChamCham(Vector2 a, Vector2 b, Color mau)
        {
            float dai = Vector2.Distance(a, b);
            int n = Mathf.Clamp(Mathf.RoundToInt(dai / 6f), 1, 120);
            for (int i = 0; i <= n; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)n);
                EditorGUI.DrawRect(new Rect(p.x - 1f, p.y - 1f, 2f, 2f), mau);
            }
        }

        // ── Kiểu chữ ─────────────────────────────────────────────────────────────

        static GUIStyle _chuO, _chuNhat;

        static GUIStyle KieuChuO
        {
            get
            {
                if (_chuO == null)
                    _chuO = new GUIStyle(EditorStyles.miniLabel)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 10,
                        richText = false,
                    };
                return _chuO;
            }
        }

        static GUIStyle KieuChuNhat
        {
            get
            {
                if (_chuNhat == null)
                {
                    _chuNhat = new GUIStyle(EditorStyles.miniLabel) { fontSize = 9, wordWrap = true };
                    _chuNhat.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
                }
                return _chuNhat;
            }
        }
    }
}

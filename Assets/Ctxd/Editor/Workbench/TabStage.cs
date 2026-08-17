using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Ctxd.Config;

namespace Ctxd.EditorTools
{
    /// <summary>
    /// Tab MÀN CHƠI &amp; ĐỊA HÌNH — sửa <c>stages.json</c> và file kịch bản <c>&lt;Id&gt;.json</c> của
    /// từng màn, CÙNG LÚC, vì một màn chơi vốn nằm ở hai chỗ và hai chỗ đó không tự đồng bộ.
    /// <para><b>Ràng buộc số một: tab này KHÔNG TỰ TÍNH và KHÔNG KHAI LẠI một chữ nào.</b> Form sinh
    /// ra từ bảng mô tả qua <see cref="FieldDrawer"/>; luật đặt Id, luật tạo/xoá màn, luật chép tướng
    /// nằm ở <see cref="StageEditModel"/> (thuần C#, có test); cảnh báo "thẻ hứa một đằng, đánh ra một
    /// nẻo" lấy nguyên từ <see cref="ConfigValidator"/> chứ không tính lại.</para>
    /// <para><b>Ràng buộc số hai: ba chốt chặn chống mất dữ liệu, y như hai tab trước.</b>
    /// (a) gói việc đang làm dở vào phiên để sống qua lần Unity biên dịch lại;
    /// (b) nhớ DẤU của CẢ HAI file, file đổi từ bên ngoài thì kêu to và cho chọn — và hỏi lại dấu ấy
    /// NGAY TRƯỚC MỖI LẦN GHI, vì tab Tướng cũng mở được file kịch bản;
    /// (c) hỏi trước khi rời thứ đang sửa dở.</para>
    /// </summary>
    sealed class TabStage : IWorkbenchTab
    {
        const float CotTrai = 300f;
        const float CaoDanhSach = 200f;

        // ── Trạng thái ───────────────────────────────────────────────────────────
        string _dir;                       // thư mục dữ liệu (lấy từ cửa sổ, KHÔNG tự dò)
        bool _daThuNap;                    // nạp hỏng thì đừng thử lại mỗi frame

        StageEditModel _mh;
        ArtCatalog _kho = ArtCatalog.Rong;

        /// <summary>Sổ tướng, CHỈ ĐỌC — nguồn để chép tướng sang kịch bản. Tab này không sửa nó.</summary>
        RosterEditModel _soTuong;

        string _loiNap = "", _loiLuu = "", _tinNhan = "";

        /// <summary>"Dấu" của hai file lúc ta ĐỌC (hoặc GHI) gần nhất — xem
        /// <see cref="ConfigDocStore.DauFile"/>. Là thứ duy nhất cho biết có ai sửa file từ bên ngoài
        /// hay không, kể cả khi "ai đó" là chính cửa sổ này ở tab bên cạnh.</summary>
        string _dauStages = "", _dauKichBan = "";

        /// <summary>Ảnh chụp phiên KHÔNG áp được vì file đã bị sửa từ bên ngoài — đang chờ người dùng
        /// chọn một trong hai đường. Khác null nghĩa là khung xung đột đang hiện.</summary>
        StageEditSession _phienXungDot;

        string _phienCho;
        string _canhBaoPhien;

        string _loc = "";

        /// <summary>Ô lọc ĐANG DÙNG ĐỂ VẼ, chốt lại ở sự kiện Layout — xem ghi chú cùng tên ở
        /// <see cref="TabGeneral"/>: gõ một chữ mà số dòng đổi ngay giữa frame là lỗi "Getting control
        /// N's position in a group with only N controls".</summary>
        string _locVe = "";

        Vector2 _cuonDS, _cuonForm;
        ConfigIssue _choXem;

        /// <summary>Canh chừng CẢ HAI file bị sửa từ bên ngoài cửa sổ — mỗi file một cái đồng hồ
        /// riêng, không thì lần hỏi của file này ăn mất nhịp hỏi của file kia.</summary>
        readonly TheoDoiFile _theoDoiStages = new TheoDoiFile();
        readonly TheoDoiFile _theoDoiKichBan = new TheoDoiFile();

        /// <summary>Lời báo "file vừa bị sửa từ bên ngoài mà bạn đang có việc dở" — hiện tới khi tự tắt.</summary>
        string _canhBaoNgoai;

        int _pheThem;                      // phe nào khi chép tướng từ sổ
        int _tuongThem;                    // tướng nào trong sổ

        /// <summary>Phát hiện của bộ soát lỗi cho RIÊNG cặp file đang mở, tính lại ở sự kiện Layout
        /// khi có gì đó đổi. Không tính mỗi frame: IMGUI vẽ lại rất nhiều lần cho một cú chuột.</summary>
        readonly List<ConfigIssue> _phatHien = new List<ConfigIssue>();
        bool _canSoatLai = true;

        /// <summary>File kịch bản đang mở CÓ MẶT trên đĩa hay không, chụp cùng lúc với
        /// <see cref="_phatHien"/>. Cần vì "sẽ tạo mới" và "sẽ ghi đè lên một file đã có" là hai câu
        /// phải nói khác hẳn nhau.</summary>
        bool _fileKichBanCoTrenDia;

        /// <summary>Việc người dùng vừa bấm, XỬ LÝ Ở CUỐI <see cref="Draw"/>: hộp thoại "còn thay đổi
        /// chưa lưu" là modal, mà bật nó lên giữa chừng thì các nhóm layout của IMGUI đang mở dở — và
        /// mấy việc này còn đổi số phần tử của danh sách đang vẽ.</summary>
        enum Lenh
        {
            Khong, ChonMan, ThemMan, XoaMan, LenTren, XuongDuoi,
            NapLai, ChuyenFileKichBan, ChepTuong, Luu, GiuBanDia, DungBanSuaDo,
        }

        Lenh _xinLenh;
        int _xinChon = -1;

        // ── Giao kèo với cửa sổ ──────────────────────────────────────────────────

        public string Title => "Màn chơi & Địa hình";

        public string MoTa => "Thêm/sửa màn chơi và xếp quân hai phe cho từng trận. Tạo màn mới sinh "
                            + "ĐỦ CẢ HAI CHỖ: thẻ màn trong stages.json và file kịch bản <Id>.json.";

        public bool Dirty => _mh != null && _mh.Dirty;

        /// <summary>Tab này ghi tới HAI file, và ghi cái nào là tuỳ nửa nào đang dở — nên phải soi
        /// đúng hai cờ mà <see cref="Save"/> soi, chứ không khai bừa cả hai. Khai thừa file kịch bản
        /// sẽ chặn oan nút "Lưu tất cả" mỗi khi tab Tướng cũng đang mở đúng file đó mà ở đây chỉ sửa
        /// mỗi cái thẻ.</summary>
        public string[] FileSeGhi
        {
            get
            {
                if (_mh == null) return new string[0];
                var ds = new List<string>(2);
                if (_mh.BanThe) ds.Add(StageEditModel.FileStages);
                if (_mh.BanKichBan && _mh.KichBan != null && !string.IsNullOrEmpty(_mh.FileKichBan))
                    ds.Add(_mh.FileKichBan);
                return ds.ToArray();
            }
        }

        /// <summary>Chưa có ngăn xếp hoàn tác — cùng lý do với tab Tướng, xem ghi chú ở đó.</summary>
        public string HoanTac()
            => "Tab này chưa có hoàn tác. Muốn bỏ hết thay đổi chưa lưu thì bấm \"Nạp lại từ đĩa\".";

        /// <summary>
        /// Ghi CẢ HAI file, mỗi file chỉ khi nó thật sự bẩn.
        /// <para><b>Hỏi lại dấu file ngay trước khi ghi</b> (chốt (b) đem ra tận đường ghi): bàn công
        /// cụ có hai tab mở được cùng một file kịch bản — tab Tướng cũng sửa <c>stage_*.json</c> —
        /// nên "ai đó vừa sửa file" rất có thể là chính người dùng ở tab bên cạnh năm giây trước. Ghi
        /// đè lúc đó là xoá việc họ vừa làm xong, và KHÔNG có gì báo.</para>
        /// <para>Ghi thẻ màn TRƯỚC, kịch bản SAU, và tắt cờ bẩn từng cái một: lần ghi thứ hai hỏng
        /// được (đĩa đầy, file bị khoá), mà lúc đó nửa đã ghi phải được ghi nhận là đã ghi.</para>
        /// </summary>
        public bool Save(out string error)
        {
            error = "";
            if (_mh == null)
            {
                error = "chưa mở được stages.json nên không có gì để lưu.";
                return false;
            }

            if (_mh.BanThe)
            {
                if (BiSuaTuBenNgoai(StageEditModel.FileStages, _dauStages, out error)) return false;
                if (!ConfigDocStore.WriteJObject(_dir, StageEditModel.FileStages, _mh.Doc, out error))
                    return false;
                _mh.MarkSavedThe();
                // File vừa đổi — do CHÍNH TA. Không cập nhật dấu thì lần ghi sau tưởng người khác vừa
                // sửa file và từ chối một cách hoàn toàn vô cớ.
                _dauStages = ConfigDocStore.DauFile(_dir, StageEditModel.FileStages);
            }

            if (_mh.BanKichBan && _mh.KichBan != null)
            {
                if (BiSuaTuBenNgoai(_mh.FileKichBan, _dauKichBan, out error)) return false;
                if (!ConfigDocStore.WriteJObject(_dir, _mh.FileKichBan, _mh.KichBan, out error))
                    return false;
                _mh.MarkSavedKichBan();
                _dauKichBan = ConfigDocStore.DauFile(_dir, _mh.FileKichBan);
            }

            // Id vừa đổi/thêm thì mọi ô "trỏ tới" phải chào danh sách mới ngay, và danh sách file kịch
            // bản có thật vừa dài ra thêm một cái.
            _kho = ArtCatalog.Doc(_dir, CtxdWorkbench.KhoNgoaiHinh());
            DoFileKichBanCoThat();
            _canSoatLai = true;
            _loiLuu = "";
            return true;
        }

        /// <summary>true = KHÔNG được ghi, kèm câu nói rõ vì sao và lối thoát.</summary>
        bool BiSuaTuBenNgoai(string file, string dauLucNap, out string error)
        {
            if (!ConfigDocStore.FileDaDoiTuLucNap(_dir, file, dauLucNap))
            {
                error = "";
                return false;
            }
            error = $"KHÔNG ghi '{file}': từ lúc tab này đọc nó tới giờ, file trên đĩa đã bị SỬA TỪ BÊN "
                  + "NGOÀI (tab Tướng cũng mở được file kịch bản, hoặc server ghi đè, hoặc git checkout). "
                  + "Ghi đè bây giờ là xoá việc của bên kia trong im lặng. Bấm \"Nạp lại từ đĩa\" rồi "
                  + "làm lại thay đổi của bạn — hoặc chép nó ra chỗ khác trước khi nạp lại.";
            return true;
        }

        /// <summary>Khay soát lỗi trỏ tới một chỗ trong stages.json hoặc trong một file kịch bản.
        /// <para>Chỉ GHI LẠI ý định chứ không nhảy ngay: chuyển màn là VỨT kịch bản đang mở, và ở đây
        /// đang giữa lúc cửa sổ vẽ — hộp thoại hỏi lại phải đợi tới cuối frame.</para>
        /// <para>Cũng để dành tới lần VẼ kế tiếp: người dùng bấm dòng lỗi lúc đang đứng ở tab khác,
        /// mà tab này chỉ đọc stages.json ở lần vẽ đầu tiên của nó — làm ngay tại đây thì chưa có
        /// màn nào để mà chọn.</para></summary>
        public void Reveal(ConfigIssue issue)
        {
            _choXem = issue;
            _choXemChuaXu = issue != null;
        }

        /// <summary>Còn một lời nhắn của khay soát lỗi chưa kịp đem ra chọn màn.</summary>
        bool _choXemChuaXu;

        void ThuChiChoXem()
        {
            if (!_choXemChuaXu) return;
            _choXemChuaXu = false;
            if (_choXem == null || _mh == null) return;

            int i = -1;
            if (string.Equals(_choXem.File, StageEditModel.FileStages, StringComparison.OrdinalIgnoreCase))
                i = _mh.ChiSoTheoDuong(_choXem.Path);
            else if (!string.IsNullOrEmpty(_choXem.File))
                i = _mh.ChiSoTheoId(StageEditModel.IdCuaFile(_choXem.File));

            if (i >= 0 && i != _mh.Selected) { _xinChon = i; _xinLenh = Lenh.ChonMan; }
        }

        // ── (a) Sống qua lần Unity nạp lại miền ứng dụng ─────────────────────────

        public string LuuPhien() => StageEditSession.Pack(_mh, _loc, _dauStages, _dauKichBan);

        public void KhoiPhucPhien(string phien) => _phienCho = phien;

        /// <summary>Áp ảnh chụp phiên trước lên tài liệu VỪA NẠP LẠI — gọi ngay sau khi đọc file.
        /// <para>(b) Trước khi áp, so DẤU của cả hai file: file đã đổi từ bên ngoài thì KHÔNG đè, mà
        /// giữ bản trên đĩa và để người dùng chọn.</para></summary>
        void ApPhienDaCat()
        {
            var p = StageEditSession.Unpack(_phienCho);
            _phienCho = null;
            if (p == null) return;

            // Dấu đem so phải là dấu của ĐÚNG file kịch bản trong ảnh chụp — người dùng có thể đã
            // chuyển sang màn khác trước khi Unity biên dịch lại.
            string dauKbBayGio = string.IsNullOrEmpty(p.FileKichBan)
                               ? "" : ConfigDocStore.DauFile(_dir, p.FileKichBan);

            if (p.FileDaDoiTuBenNgoai(_dauStages, dauKbBayGio))
            {
                _phienXungDot = p;
                return;
            }
            ApPhien(p, false);
        }

        /// <summary><paramref name="deLenBanDia"/> = người dùng CHỦ ĐỘNG chọn đè lên bản trên đĩa (chỉ
        /// khung xung đột mới truyền true) — câu cảnh báo phải nói khác hẳn, vì đó là lúc thao tác Lưu
        /// tiếp theo sẽ xoá việc của người khác.</summary>
        void ApPhien(StageEditSession p, bool deLenBanDia)
        {
            var m = p.DungLaiMoHinh();
            if (m == null)
            {
                _canhBaoPhien = "Unity vừa biên dịch lại script. Bản sửa dở ĐÃ được giữ lại nhưng không "
                              + "dựng lại nổi (nội dung trong khe phiên đã hỏng) — thứ đang hiện là bản "
                              + "TRÊN ĐĨA. Kiểm lại hai file trước khi bấm Lưu.";
                return;
            }

            _mh = m;
            _loc = _locVe = p.Loc ?? "";
            _dauKichBan = string.IsNullOrEmpty(m.FileKichBan)
                        ? "" : ConfigDocStore.DauFile(_dir, m.FileKichBan);
            DoFileKichBanCoThat();
            FieldDrawer.QuenViecChoLam();      // tài liệu vừa bị thay hẳn
            _canSoatLai = true;

            string co = m.KichBanChuaCoTrenDia
                      ? $" Kịch bản \"{m.FileKichBan}\" CHƯA hề có trên đĩa — bấm Lưu mới sinh ra nó."
                      : "";
            _canhBaoPhien = deLenBanDia
                ? "Bạn đã chọn DÙNG LẠI bản sửa dở. Bản trên đĩa đang KHÁC — lần bấm Lưu tới sẽ ĐÈ LÊN "
                + "nó (bản cũ vẫn còn ở file .bak cạnh đó). Muốn quay lại bản trên đĩa thì bấm "
                + "\"Nạp lại từ đĩa\" trước khi Lưu." + co
                : "Unity vừa biên dịch lại script. Bản sửa dở của màn chơi đã được khôi phục và vẫn "
                + "đang ở trạng thái CHƯA LƯU — bấm Lưu mới ra tới đĩa." + co;
        }

        // ── Vẽ ───────────────────────────────────────────────────────────────────

        public void Draw(CtxdWorkbench w)
        {
            // Phải gọi TRƯỚC mọi ô nhập: nó chạy nốt những việc đổi cấu trúc đã xin ở frame trước và
            // chốt trạng thái gập/mở cho cả frame này.
            if (FieldDrawer.BatDauFrame() && _mh != null) DanhDauSuaSauViecChoLam();

            NapNeuCan(w.DataDir);
            ThuChiChoXem();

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

            if (_mh == null)
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(
                    string.IsNullOrEmpty(_loiNap) ? "chưa mở được stages.json." : _loiNap,
                    MessageType.Error);
                // Cố ý KHÔNG mở ra một tài liệu rỗng cho bấm Lưu: một lần Lưu như thế là xoá trắng
                // danh sách màn của cả dự án.
                if (GUILayout.Button("Thử nạp lại", GUILayout.Width(120f))) _daThuNap = false;
                return;
            }

            if (Event.current.type == EventType.Layout && _canSoatLai) SoatLaiCapDangMo();

            VeThanhTren();

            EditorGUILayout.BeginHorizontal();
            VeCotDanhSach();
            VeCotForm();
            EditorGUILayout.EndHorizontal();

            VeThanhDuoi();

            if (!string.IsNullOrEmpty(_loiLuu)) EditorGUILayout.HelpBox(_loiLuu, MessageType.Error);
            if (!string.IsNullOrEmpty(_tinNhan)) EditorGUILayout.HelpBox(_tinNhan, MessageType.Info);

            // Xử lý ở CUỐI, khi mọi nhóm layout đã đóng.
            if (_xinLenh != Lenh.Khong)
            {
                var lenh = _xinLenh;
                _xinLenh = Lenh.Khong;      // xoá lệnh TRƯỚC khi làm: hộp thoại hỏng cũng không kẹt lại
                LamLenh(lenh);
            }
        }

        /// <summary>
        /// Bộ vẽ ô nhập vừa làm xong một việc ĐỔI CẤU TRÚC đã xin từ frame trước (xoá một khoá lạ,
        /// thêm/xoá một tướng trong kịch bản…). Nó không nói việc đó rơi vào tài liệu nào.
        /// <para>Không đoán được thì đánh dấu CẢ HAI — trừ khi chỉ có một tài liệu đang mở. Đánh dấu
        /// thừa một file thì cùng lắm là ghi lại y nguyên nội dung cũ (đã báo trước ở thanh dưới rằng
        /// lần Lưu xếp lại định dạng, và vẫn có .bak); đánh dấu thiếu thì người dùng đóng cửa sổ và
        /// mất trắng việc vừa làm, không ai hỏi gì.</para>
        /// </summary>
        void DanhDauSuaSauViecChoLam()
        {
            _mh.DanhDauSuaThe();
            if (_mh.KichBan != null) _mh.DanhDauSuaKichBan();
            _mh.QuetLai();          // việc vừa làm có thể là xoá một khoá lạ ngay trên thẻ màn
            _canSoatLai = true;
        }

        // ── Thanh trên ───────────────────────────────────────────────────────────

        void VeThanhTren()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label(new GUIContent(
                "Một màn chơi nằm ở HAI file: thẻ giới thiệu trong stages.json và trận đánh thật trong "
                + "<Id>.json. Sửa ở đây là sửa cả hai.",
                "Hai file này KHÔNG tự đồng bộ với nhau. Thẻ màn chỉ là lời quảng cáo ở màn \"Chọn "
                + "màn\"; địa hình, phe địch và quân số THẬT nằm trong file kịch bản."),
                EditorStyles.miniLabel);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("Nạp lại từ đĩa",
                    "Vứt bản đang sửa và đọc lại cả hai file. Sẽ hỏi nếu còn thay đổi chưa lưu."),
                    GUILayout.Width(120f)))
                _xinLenh = Lenh.NapLai;
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>
        /// (b) Khung XUNG ĐỘT: bản sửa dở giữ được qua lần biên dịch lại, nhưng file trên đĩa đã bị
        /// đổi từ bên ngoài trong lúc đó. Hiện RÕ hai đường và để người dùng chọn — công cụ không được
        /// tự quyết hộ, vì cả hai đường đều xoá việc của một bên.
        /// </summary>
        void VeKhungXungDot()
        {
            if (_phienXungDot == null) return;

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                "XUNG ĐỘT: trong lúc Unity biên dịch lại, file màn chơi trên đĩa đã bị SỬA TỪ BÊN NGOÀI "
                + "(server ghi đè, git checkout, tab Tướng, hay ai đó mở cùng dự án).\n\n"
                + "• Bản TRÊN ĐĨA: đang hiện trên màn hình.\n"
                + "• Bản SỬA DỞ của bạn: đã giữ lại, CHƯA mất.\n\n"
                + "Công cụ KHÔNG tự chọn hộ: đường nào cũng bỏ đi việc của một bên.",
                MessageType.Warning);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Giữ bản trên đĩa",
                    "Bỏ bản sửa dở, dùng thứ đang có trên đĩa."), GUILayout.Width(150f)))
                _xinLenh = Lenh.GiuBanDia;
            if (GUILayout.Button(new GUIContent("Dùng lại bản sửa dở của tôi",
                    "Khôi phục thứ bạn đang sửa. Lần bấm Lưu tới sẽ ĐÈ lên bản trên đĩa."),
                    GUILayout.Width(220f)))
                _xinLenh = Lenh.DungBanSuaDo;
            EditorGUILayout.EndHorizontal();
        }

        // ── Cột trái: danh sách màn ──────────────────────────────────────────────

        void VeCotDanhSach()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(CotTrai));

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Lọc", GUILayout.Width(24f));
            _loc = EditorGUILayout.TextField(_loc ?? "");
            EditorGUILayout.EndHorizontal();

            if (Event.current.type == EventType.Layout) _locVe = _loc;
            var hien = _mh.Loc(_locVe);
            GUILayout.Label($"{hien.Count}/{_mh.Man.Count} màn", EditorStyles.miniLabel);

            _cuonDS = EditorGUILayout.BeginScrollView(_cuonDS, GUILayout.Height(CaoDanhSach));
            for (int k = 0; k < hien.Count; k++)
            {
                int i = hien[k];
                var muc = _mh.Man[i];

                // Dấu ⚠ ngay trên dòng: thẻ màn không có kịch bản là lỗi ÂM THẦM nhất của cả bộ config
                // — bấm vào màn thì game rơi về một trận mặc định dựng sẵn, không một lời nào.
                bool thieu = !_mh.CoFileKichBan(muc.Id);
                var nhan = new GUIContent(
                    (thieu ? "⚠  " : "") + muc.Nhan,
                    thieu ? "Không có file kịch bản '" + muc.FileKichBan + "' — bấm vào màn này thì game "
                          + "không tìm thấy trận và rơi về một trận mặc định dựng sẵn."
                          : muc.FileKichBan);

                bool dangMo = i == _mh.Selected;
                if (GUILayout.Toggle(dangMo, nhan, EditorStyles.miniButton) && !dangMo)
                {
                    _xinChon = i;
                    _xinLenh = Lenh.ChonMan;   // (c) chuyển màn là VỨT kịch bản đang mở → phải hỏi
                }
            }
            EditorGUILayout.EndScrollView();

            VeNutDanhSach();

            if (_choXem != null)
                EditorGUILayout.HelpBox(
                    "Khay soát lỗi trỏ tới:\n" + _choXem.File + " : " + _choXem.Path + "\n" + _choXem.Message,
                    MessageType.Info);

            EditorGUILayout.EndVertical();
        }

        void VeNutDanhSach()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("+ Thêm màn",
                    "Tạo một màn mới — SINH CẢ HAI CHỖ: thẻ trong stages.json và file kịch bản "
                    + "<Id>.json. Quên một trong hai là lỗi hay gặp nhất khi làm tay.")))
                _xinLenh = Lenh.ThemMan;

            using (new EditorGUI.DisabledScope(_mh.DangMo == null))
            {
                if (GUILayout.Button(new GUIContent("Xoá màn",
                        "Bỏ thẻ màn khỏi stages.json. File kịch bản trên đĩa KHÔNG bị xoá — sẽ hỏi lại.")))
                    _xinLenh = Lenh.XoaMan;
            }
            EditorGUILayout.EndHorizontal();

            using (new EditorGUI.DisabledScope(_mh.DangMo == null))
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("Thứ tự thẻ",
                    "Thứ tự trong mảng CHÍNH LÀ thứ tự thẻ hiện ở màn \"Chọn màn\"."),
                    EditorStyles.miniLabel);
                if (GUILayout.Button(new GUIContent("▲", "Đưa lên trước"), GUILayout.Width(30f)))
                    _xinLenh = Lenh.LenTren;
                if (GUILayout.Button(new GUIContent("▼", "Đưa xuống sau"), GUILayout.Width(30f)))
                    _xinLenh = Lenh.XuongDuoi;
                EditorGUILayout.EndHorizontal();
            }
        }

        // ── Cột phải ─────────────────────────────────────────────────────────────

        void VeCotForm()
        {
            EditorGUILayout.BeginVertical();

            var muc = _mh.DangMo;
            if (muc == null)
            {
                EditorGUILayout.HelpBox("Chưa chọn màn nào — bấm một dòng ở danh sách bên trái, hoặc "
                                      + "bấm \"+ Thêm màn\".", MessageType.None);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.LabelField(muc.DuongCoId, EditorStyles.boldLabel);
            VeTinhTrangFile(muc);
            VePhatHien();

            _cuonForm = EditorGUILayout.BeginScrollView(_cuonForm);

            EditorGUILayout.LabelField(new GUIContent("THẺ MÀN — " + StageEditModel.FileStages,
                "Lời quảng cáo hiện ở màn \"Chọn màn\". Mấy trường ở đây KHÔNG đổi một con số nào của "
                + "trận đánh."), EditorStyles.boldLabel);
            FieldDrawer.DatToSang(DuongToSang(StageEditModel.FileStages, muc));
            // Khoá gập/mở dùng chung cho MỌI màn ("the.X" chứ không "stage_quando.X"): mở một khối ra
            // rồi lướt qua từng màn thì nó phải ở nguyên đó, không đóng sập mỗi lần bấm.
            if (FieldDrawer.VeCaBang(ConfigSchema.Get("stage"), muc.Obj, _kho, "the", 0))
            {
                _mh.DanhDauSuaThe();
                // BẮT BUỘC quét lại: bộ vẽ ô nhập ghi thẳng vào cây JSON, nên Id mà mô hình đang giữ
                // là bản CŨ cho tới khi có ai bảo nó đọc lại. Thiếu dòng này thì người dùng sửa Id
                // xong mà cảnh báo "Id đã lệch tên file kịch bản" không bao giờ hiện ra — đúng cái bẫy
                // tab này sinh ra để chặn.
                _mh.QuetLai();
                _canSoatLai = true;
            }

            EditorGUILayout.Space(10f);
            VeKichBan();

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// Khung TÌNH TRẠNG hai file — thứ quan trọng nhất của cả tab này. Hai cái bẫy của màn chơi
        /// đều vô hình nếu không có nó: thẻ không có kịch bản, và Id đã đổi mà tên file thì chưa.
        /// </summary>
        void VeTinhTrangFile(MucMan muc)
        {
            string loiId;
            if (!StageEditModel.IdManHopLe(muc.Id, out loiId))
                EditorGUILayout.HelpBox("Id không dùng được: " + loiId, MessageType.Error);

            if (_mh.IdLechFileKichBan)
            {
                EditorGUILayout.HelpBox(
                    $"Id đang là \"{muc.Id}\" nhưng kịch bản đang mở là \"{_mh.FileKichBan}\".\n\n"
                    + "Id màn CHÍNH LÀ tên file kịch bản. Để nguyên thế này thì bấm vào màn sẽ không "
                    + $"tìm thấy trận (game rơi về một trận mặc định dựng sẵn), trừ khi trên đĩa đã có "
                    + $"sẵn một file \"{muc.FileKichBan}\" khác.",
                    MessageType.Error);
                if (GUILayout.Button(new GUIContent($"Đem kịch bản đang mở sang \"{muc.FileKichBan}\"",
                        "Lần Lưu tới sẽ SINH file mới với nội dung đang mở. File cũ vẫn nằm nguyên trên "
                        + "đĩa — công cụ này không xoá file bao giờ."), GUILayout.Width(360f)))
                    _xinLenh = Lenh.ChuyenFileKichBan;
                return;
            }

            if (_mh.KichBan == null)
            {
                EditorGUILayout.HelpBox(
                    $"Chưa mở được kịch bản \"{muc.FileKichBan}\": "
                    + (string.IsNullOrEmpty(_mh.LoiKichBan) ? "không có file này." : _mh.LoiKichBan)
                    + "\n\nBấm vào màn này trong game sẽ không tìm thấy trận và rơi về một trận mặc "
                    + "định dựng sẵn.", MessageType.Error);
                return;
            }

            if (_mh.KichBanChuaCoTrenDia)
                EditorGUILayout.HelpBox(_fileKichBanCoTrenDia
                    ? $"⚠ Kịch bản sẽ ghi vào \"{_mh.FileKichBan}\" — file này ĐÃ CÓ SẴN trên đĩa và bấm "
                    + "Lưu sẽ GHI ĐÈ lên nó (bản cũ giữ ở file .bak cạnh đó)."
                    : $"Kịch bản \"{_mh.FileKichBan}\" chưa có trên đĩa — bấm Lưu để tạo nó.",
                    _fileKichBanCoTrenDia ? MessageType.Warning : MessageType.Info);
        }

        /// <summary>Phát hiện của bộ soát lỗi cho RIÊNG cặp file đang mở, đặt ngay cạnh chỗ người dùng
        /// vừa gõ. Câu chữ lấy nguyên từ <see cref="ConfigValidator"/> — tab không tự nghĩ ra một lời
        /// cảnh báo nào.</summary>
        void VePhatHien()
        {
            if (_phatHien.Count == 0) return;
            foreach (var i in _phatHien)
                EditorGUILayout.HelpBox(
                    (string.IsNullOrEmpty(i.Path) ? i.File : i.File + " : " + i.Path) + "\n" + i.Message
                    + (string.IsNullOrEmpty(i.Suggestion) ? "" : "\n(" + i.Suggestion + ")"),
                    i.Level == IssueLevel.Error ? MessageType.Error : MessageType.Warning);
        }

        void VeKichBan()
        {
            if (_mh.KichBan == null) return;

            EditorGUILayout.LabelField(new GUIContent("KỊCH BẢN — " + _mh.FileKichBan,
                "Trận đánh THẬT. Địa hình ở đây mới là địa hình quân ta đánh; địa hình trên thẻ màn "
                + "chỉ là nhãn."), EditorStyles.boldLabel);

            VeChepTuong();

            FieldDrawer.DatToSang(DuongToSang(_mh.FileKichBan, null));
            if (FieldDrawer.VeCaBang(ConfigSchema.Get("scenario"), _mh.KichBan, _kho, "kichban", 0))
            {
                _mh.DanhDauSuaKichBan();
                _canSoatLai = true;
            }
        }

        /// <summary>Đường dẫn của chỗ sai để bộ vẽ ô nhập tô khung vàng đúng một ô — "" = không tô.
        /// <para>Tab này bày RA HAI form cùng lúc (thẻ màn và kịch bản), mà mỗi form là một file
        /// khác nhau — nên phải hỏi cả tên file, không thì lỗi của thẻ màn đi tô vào ô của kịch bản.
        /// <paramref name="muc"/> khác null nghĩa là còn phải khớp đúng MÀN đang mở.</para></summary>
        string DuongToSang(string file, MucMan muc)
        {
            if (_choXem == null || _mh == null) return "";
            if (!string.Equals(_choXem.File, file, StringComparison.OrdinalIgnoreCase)) return "";
            if (muc == null) return _choXem.Path;
            int i = _mh.ChiSoTheoDuong(_choXem.Path);
            return i >= 0 && i == _mh.Selected ? _choXem.Path : "";
        }

        /// <summary>Chép một tướng từ sổ tướng sang một phe. Cần thiết vì tướng trong kịch bản là bản
        /// khai ĐỘC LẬP đủ chỉ số — gõ tay lại từng con số cho mỗi màn là việc không ai làm nổi.</summary>
        void VeChepTuong()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

            if (_soTuong == null || _soTuong.Tuong.Count == 0)
            {
                GUILayout.Label(new GUIContent("Chưa đọc được sổ tướng (roster.json) nên không chép "
                    + "tướng sẵn có sang đây được. Vẫn thêm tay được ở mục Offense/Defense phía dưới."),
                    EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
                return;
            }

            GUILayout.Label(new GUIContent("Chép từ sổ tướng",
                "Chép CẢ tướng (đủ chỉ số, chiến pháp) từ roster.json sang phe này. Tướng trong kịch "
                + "bản là bản khai độc lập — khai mỗi cái Id thì ra trận là một tướng rỗng toàn chỉ "
                + "số mặc định."), GUILayout.Width(110f));

            var phe = _mh.MangTuongKichBan();
            if (phe.Count > 0)
            {
                _pheThem = Mathf.Clamp(_pheThem, 0, phe.Count - 1);
                _pheThem = EditorGUILayout.Popup(_pheThem, phe.ToArray(), GUILayout.Width(120f));
            }

            var ten = new string[_soTuong.Tuong.Count];
            for (int i = 0; i < ten.Length; i++) ten[i] = _soTuong.Tuong[i].Nhan;
            _tuongThem = Mathf.Clamp(_tuongThem, 0, ten.Length - 1);
            _tuongThem = EditorGUILayout.Popup(_tuongThem, ten);

            if (GUILayout.Button("Chép vào", GUILayout.Width(80f))) _xinLenh = Lenh.ChepTuong;
            EditorGUILayout.EndHorizontal();
        }

        // ── Thanh dưới ───────────────────────────────────────────────────────────

        void VeThanhDuoi()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

            // Để dành tới cuối frame như mọi lệnh khác: một lần Lưu HỎNG sinh thêm một khung báo lỗi
            // ở cuối tab, mà khung ấy chưa được đo ở lượt bố cục của frame này.
            using (new EditorGUI.DisabledScope(!Dirty))
                if (GUILayout.Button("Lưu", GUILayout.Width(60f))) _xinLenh = Lenh.Luu;

            GUILayout.Space(8f);
            string se = _mh.BanThe && _mh.BanKichBan ? "cả hai file"
                      : _mh.BanThe ? StageEditModel.FileStages
                      : _mh.BanKichBan ? _mh.FileKichBan : "(chưa có gì đổi)";
            GUILayout.Label(new GUIContent(
                "Lần Lưu sẽ ghi: " + se + ". Định dạng file được XẾP LẠI (nội dung không đổi; bản cũ "
                + "giữ ở .bak).",
                "Công cụ dựng lại file từ cây JSON nên nó xếp theo lối chung: khối ngắn gộp một dòng, "
                + "khối dài xuống dòng. Không thư viện JSON nào giữ được nguyên từng dòng bạn đã gõ."),
                EditorStyles.miniLabel);

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        // ── Việc người dùng vừa bấm ──────────────────────────────────────────────

        void LamLenh(Lenh lenh)
        {
            string loi;
            switch (lenh)
            {
                case Lenh.ChonMan:
                    // (c) Chuyển màn là chỗ THẬT SỰ mất kịch bản đang sửa dở — nó bị vứt khỏi RAM.
                    if (_xinChon >= 0 && _xinChon < _mh.Man.Count && DuocPhepRoiKichBan())
                    {
                        _mh.Selected = _xinChon;
                        MoKichBanCuaManDangChon();
                    }
                    _xinChon = -1;
                    return;

                case Lenh.ThemMan:
                    if (DuocPhepRoiKichBan()) ThemMan();
                    return;

                case Lenh.XoaMan: XoaMan(); return;

                case Lenh.LenTren:
                    if (!_mh.DoiCho(_mh.Selected, -1, out loi)) _loiLuu = loi; else _canSoatLai = true;
                    return;

                case Lenh.XuongDuoi:
                    if (!_mh.DoiCho(_mh.Selected, +1, out loi)) _loiLuu = loi; else _canSoatLai = true;
                    return;

                case Lenh.NapLai:
                    if (DuocPhepRoiTaiLieu()) _daThuNap = false;   // nạp lại ở đầu frame sau
                    return;

                case Lenh.ChuyenFileKichBan:
                    if (!_mh.ChuyenKichBanSangId(out loi)) { _loiLuu = loi; return; }
                    _dauKichBan = ConfigDocStore.DauFile(_dir, _mh.FileKichBan);
                    DoFileKichBanCoThat();
                    _canSoatLai = true;
                    _tinNhan = $"Kịch bản sẽ ghi vào \"{_mh.FileKichBan}\" khi bấm Lưu. File cũ vẫn nằm "
                             + "nguyên trên đĩa — công cụ này không xoá file bao giờ, nên nếu không "
                             + "cần nữa thì xoá tay.";
                    return;

                case Lenh.ChepTuong: ChepTuong(); return;

                case Lenh.Luu:
                    _loiLuu = Save(out loi) ? "" : loi;
                    if (string.IsNullOrEmpty(_loiLuu)) _tinNhan = "Đã lưu.";
                    return;

                case Lenh.GiuBanDia:
                    _phienXungDot = null;
                    _canhBaoPhien = "Đã bỏ bản sửa dở và giữ nguyên bản trên đĩa.";
                    return;

                case Lenh.DungBanSuaDo:
                {
                    var p = _phienXungDot;
                    _phienXungDot = null;
                    if (p != null) ApPhien(p, true);
                    return;
                }
            }
        }

        void ThemMan()
        {
            string loi;
            int i = _mh.ThemMan(StageEditModel.GoiYIdMacDinh, out loi);
            if (i < 0) { _loiLuu = loi; return; }

            _mh.Selected = i;
            _loiLuu = "";

            // File trùng tên ĐÃ CÓ trên đĩa (mồ côi từ một màn đã xoá): DÙNG LẠI nó thay vì đè lên.
            // Đè là xoá một trận đánh đã dựng, mà người dùng thì chỉ vừa bấm "Thêm màn".
            string cu = ConfigDocStore.Read(_dir, _mh.FileKichBan);
            if (cu != null)
            {
                string loiDoc;
                var doc = ConfigDocStore.ReadJObject(_dir, _mh.FileKichBan, out loiDoc);
                if (doc != null)
                {
                    _mh.MoKichBan(_mh.FileKichBan, doc, "");
                    _tinNhan = $"Trên đĩa đã có sẵn \"{_mh.FileKichBan}\" (mồ côi từ một màn đã xoá). "
                             + "Màn mới DÙNG LẠI file đó thay vì ghi đè lên nó.";
                }
                else
                {
                    _tinNhan = $"⚠ Trên đĩa đã có \"{_mh.FileKichBan}\" nhưng file đó hỏng ({loiDoc}). "
                             + "Bấm Lưu sẽ GHI ĐÈ lên nó (bản cũ giữ ở .bak).";
                }
            }
            else _tinNhan = "";

            _dauKichBan = ConfigDocStore.DauFile(_dir, _mh.FileKichBan);
            DoFileKichBanCoThat();
            _canSoatLai = true;
        }

        void XoaMan()
        {
            var muc = _mh.DangMo;
            if (muc == null) return;

            // HỎI kể cả khi màn chẳng có gì: tab này KHÔNG có hoàn tác.
            if (!EditorUtility.DisplayDialog("Xoá màn chơi",
                    $"Xoá thẻ màn \"{muc.Nhan}\" khỏi {StageEditModel.FileStages}?\n\n"
                    + $"File kịch bản \"{muc.FileKichBan}\" KHÔNG bị xoá — công cụ này không xoá file "
                    + "bao giờ. Nó nằm lại trên đĩa và không gây hại (game không mở tới nó nữa); muốn "
                    + "dọn thì xoá tay.\n\n"
                    + "Tab này KHÔNG có hoàn tác. Việc xoá chỉ ra tới đĩa khi bạn bấm Lưu, và bản "
                    + "trước khi ghi vẫn còn ở file .bak.",
                    "Xoá thẻ màn", "Thôi")) return;

            // Kịch bản đang mở sẽ bị đóng theo → chốt (c).
            if (!DuocPhepRoiKichBan()) return;

            string loi;
            if (!_mh.XoaMan(_mh.Selected, out loi)) { _loiLuu = loi; return; }
            MoKichBanCuaManDangChon();
            _canSoatLai = true;
        }

        void ChepTuong()
        {
            if (_soTuong == null || _tuongThem < 0 || _tuongThem >= _soTuong.Tuong.Count) return;
            var phe = _mh.MangTuongKichBan();
            if (phe.Count == 0) return;

            string loi;
            string ten = phe[Mathf.Clamp(_pheThem, 0, phe.Count - 1)];
            if (!_mh.ThemTuongTuRoster(ten, _soTuong.Tuong[_tuongThem].Obj, out loi)) { _loiLuu = loi; return; }

            _tinNhan = $"Đã chép \"{_soTuong.Tuong[_tuongThem].Nhan}\" vào {ten}. Đây là một BẢN SAO độc "
                     + "lập: sửa nó không đụng gì tới sổ tướng, và sửa sổ tướng cũng không đổi màn này.";
            _canSoatLai = true;
        }

        // ── (c) Hỏi trước khi vứt ────────────────────────────────────────────────

        /// <summary>Rời KỊCH BẢN đang mở (chuyển màn, thêm màn, xoá màn). Thẻ màn thì không mất gì —
        /// mọi thẻ nằm chung một tài liệu — nên chỉ hỏi về nửa thật sự biến mất.</summary>
        bool DuocPhepRoiKichBan()
        {
            if (_mh == null || !_mh.BanKichBan) return true;
            return Hoi($"Kịch bản \"{_mh.FileKichBan}\" còn thay đổi chưa ghi ra đĩa. Rời khỏi nó là "
                     + "mất hẳn.");
        }

        /// <summary>Rời CẢ HAI tài liệu (nạp lại từ đĩa).</summary>
        bool DuocPhepRoiTaiLieu()
        {
            if (_mh == null || !_mh.Dirty) return true;
            return Hoi("Màn chơi còn thay đổi chưa ghi ra đĩa. Nạp lại là mất hẳn.");
        }

        bool Hoi(string cau)
        {
            int chon = EditorUtility.DisplayDialogComplex("Còn thay đổi chưa lưu", cau,
                                                          "Lưu rồi đi tiếp", "Ở lại", "Bỏ thay đổi");
            if (chon == 1) return false;
            if (chon != 0) return true;                 // 2 = bỏ thay đổi

            string loi;
            if (Save(out loi)) return true;
            _loiLuu = loi;                              // lưu hỏng thì Ở LẠI, không được nuốt thay đổi
            return false;
        }

        // ── Nạp ──────────────────────────────────────────────────────────────────

        /// <summary>Đọc CẶP FILE nếu chưa đọc, hoặc nếu một trong hai vừa bị người khác sửa.
        /// <para>Phải canh CẢ HAI: tab Tướng sửa được file kịch bản, còn <c>stages.json</c> thì lệnh
        /// dòng lệnh và <c>git checkout</c> đụng tới. Đang có sửa đổi chưa lưu thì KHÔNG tự nạp lại
        /// — chỉ kêu lên.</para></summary>
        void NapNeuCan(string dir)
        {
            if (_daThuNap && string.Equals(_dir, dir, StringComparison.Ordinal))
            {
                string fileKb = _mh == null ? "" : (_mh.FileKichBan ?? "");
                bool doiStages = _theoDoiStages.DaDoi(_dir, StageEditModel.FileStages, _dauStages) != null;
                bool doiKichBan = !string.IsNullOrEmpty(fileKb)
                               && _theoDoiKichBan.DaDoi(_dir, fileKb, _dauKichBan) != null;
                if (!doiStages && !doiKichBan) return;
                if (Dirty)
                {
                    _canhBaoNgoai = TheoDoiFile.CauCanhBao(doiStages ? StageEditModel.FileStages : fileKb);
                    return;
                }
            }
            _dir = dir;
            _daThuNap = true;                    // nạp hỏng thì ĐỪNG thử lại mỗi frame
            _canhBaoNgoai = null;
            _phienXungDot = null;
            _loiLuu = _tinNhan = "";
            FieldDrawer.QuenViecChoLam();        // vứt tài liệu cũ thì vứt luôn việc còn treo trên nó

            _kho = ArtCatalog.Doc(dir, CtxdWorkbench.KhoNgoaiHinh());

            string loi;
            _soTuong = RosterEditModel.Open(RosterEditModel.FileRoster,
                                            ConfigDocStore.Read(dir, RosterEditModel.FileRoster) ?? "",
                                            out loi);

            _mh = StageEditModel.Open(ConfigDocStore.Read(dir, StageEditModel.FileStages) ?? "", out _loiNap);
            // Chụp dấu NGAY SAU khi đọc, để lần ghi (và lần khôi phục) sau còn biết file có bị ai đụng
            // vào không.
            _dauStages = ConfigDocStore.DauFile(dir, StageEditModel.FileStages);
            _dauKichBan = "";
            _theoDoiStages.DatLai();
            _theoDoiKichBan.DatLai();

            if (_mh != null)
            {
                DoFileKichBanCoThat();
                if (_mh.Man.Count > 0) _mh.Selected = 0;
                MoKichBanCuaManDangChon();
            }

            ApPhienDaCat();          // đè lên bản vừa đọc ở trên nếu có việc đang làm dở
            _canSoatLai = true;
        }

        /// <summary>Đọc file kịch bản của màn đang chọn. Thiếu file / file hỏng là ca HỢP LỆ ở đây —
        /// mô hình ghi nhận lý do và khung tình trạng kêu lên.</summary>
        void MoKichBanCuaManDangChon()
        {
            var muc = _mh == null ? null : _mh.DangMo;
            if (muc == null) { if (_mh != null) _mh.DongKichBan(); _dauKichBan = ""; return; }

            string file = muc.FileKichBan;
            string loi;
            var doc = ConfigDocStore.ReadJObject(_dir, file, out loi);
            _mh.MoKichBan(file, doc, loi);
            _dauKichBan = ConfigDocStore.DauFile(_dir, file);
            _theoDoiKichBan.DatLai();
            DoFileKichBanCoThat();
            _canSoatLai = true;
        }

        /// <summary>Id màn nào CÓ file kịch bản thật trên đĩa. Đưa vào mô hình để nó soát được "thẻ
        /// màn không có kịch bản" — lớp thuần C# không đọc được thư mục.</summary>
        void DoFileKichBanCoThat()
        {
            if (_mh == null) return;

            List<string> hong;
            var cacFile = ConfigDocStore.DocMoiFileJson(_dir, out hong);
            var co = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var ten in cacFile.Keys)
            {
                if (ConfigDocStore.LaFileGoc(ten)) continue;
                co.Add(StageEditModel.IdCuaFile(ten));
            }
            // File CÓ MẶT mà hỏng vẫn tính là "có": kêu thêm câu "thiếu kịch bản" cho một file đang
            // nằm sờ sờ ở đó chỉ làm người đọc tưởng có hai chỗ sai.
            foreach (var ten in hong)
                if (!ConfigDocStore.LaFileGoc(ten)) co.Add(StageEditModel.IdCuaFile(ten));

            _mh.FileKichBanCoThat = co;
            _fileKichBanCoTrenDia = !string.IsNullOrEmpty(_mh.FileKichBan)
                                 && ConfigDocStore.DauFile(_dir, _mh.FileKichBan) != "";
        }

        void SoatLaiCapDangMo()
        {
            _canSoatLai = false;
            _phatHien.Clear();
            if (_mh != null) _phatHien.AddRange(_mh.SoatCapDangMo());
        }
    }
}

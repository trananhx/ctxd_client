using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Ctxd.Config;

namespace Ctxd.EditorTools
{
    /// <summary>
    /// Tab FX &amp; NGOẠI HÌNH — duyệt kho hình lính và kho hiệu ứng, tra xem một mã đang được dùng ở
    /// những đâu, và GÁN NHANH mã đó vào ô mã hình của một tướng.
    /// <para><b>Vì sao cần một tab riêng cho việc này:</b> mã hình là những con số trần (<c>"10"</c>,
    /// <c>"1001"</c>) nằm rải trong <c>roster.json</c> và mọi file kịch bản. Không có chỗ nào trả lời
    /// được hai câu hỏi hàng ngày — "kho có những mã nào" và "đổi mã này thì hỏng những đâu" — nên
    /// người config phải grep bằng tay, và họ sẽ bỏ sót.</para>
    /// <para><b>Không khai lại tên trường nào.</b> "VisualId", "LowHpVisualId",
    /// "LastRowMiddleVisualId" lấy từ bảng mô tả qua <see cref="FxEditModel"/>. Khai thêm một ô mã
    /// hình thứ tư vào bảng là tab này tự tra được và tự gán được.</para>
    /// <para><b>Ba chốt chặn chống mất dữ liệu</b> y như hai tab trước: (a) gói việc đang làm dở vào
    /// phiên; (b) nhớ dấu file, đổi từ bên ngoài thì kêu to và cho chọn — và hỏi lại dấu NGAY TRƯỚC
    /// KHI GHI, vì tab Tướng cũng sửa đúng những file này; (c) hỏi trước khi rời bản sửa dở.</para>
    /// </summary>
    sealed class TabFx : IWorkbenchTab
    {
        const float CotTrai = 300f;
        const float CaoDanhSachMa = 190f;
        const float CaoDanhSachFx = 220f;

        /// <summary>Kho prefab hiệu ứng, tính từ <c>Application.dataPath</c>. Art dời chỗ thì sửa ở
        /// đây — danh sách này chỉ để NGẮM (không trường config nào trỏ tới prefab), nên dò trượt cũng
        /// không làm hỏng dữ liệu, chỉ là mất một bảng tra.</summary>
        const string ThuMucFx = "Ctxd/Generated/FX";

        /// <summary>Số dòng hiệu ứng vẽ ra nhiều nhất một lần. Kho có hàng trăm prefab; vẽ hết là mỗi
        /// frame IMGUI dựng hàng trăm ô và cửa sổ giật. Lọc thu hẹp lại rồi hẵng xem.</summary>
        const int SoDongFxToiDa = 120;

        // ── Trạng thái ───────────────────────────────────────────────────────────
        string _dir;
        bool _daThuNap;

        /// <summary>Mã hình CÓ THẬT trong kho art; rỗng = chưa gom được (kho dời chỗ).</summary>
        readonly List<string> _kho = new List<string>();

        /// <summary>Số chỗ đang dùng của từng mã, gom một lần cho cả thư mục dữ liệu.</summary>
        Dictionary<string, int> _dem = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Mã đang được dùng trong dữ liệu mà kho art KHÔNG có — nếu không chào ra thì nó vô
        /// hình ở tab này và người dùng đinh ninh mọi mã trong file đều có hình thật.</summary>
        readonly List<string> _maLa = new List<string>();

        /// <summary>File có mặt mà KHÔNG parse nổi. Phải nói ra: đếm được 0 chỗ dùng trong khi có file
        /// không đọc được thì con số 0 ấy là lời hứa suông, mà người dùng lại sắp dựa vào nó.</summary>
        readonly List<string> _fileHong = new List<string>();

        string _maDangChon = "";
        readonly List<string> _noiDung = new List<string>();

        readonly List<string> _khoFx = new List<string>();
        string _locFx = "", _locFxVe = "";

        // ── Chỗ gán ──────────────────────────────────────────────────────────────
        readonly List<string> _cacFile = new List<string>();
        string _file = RosterEditModel.FileRoster;
        RosterEditModel _mh;
        int _oMaHinh;                      // ô mã hình thứ mấy của tướng
        string _loiNap = "", _loiLuu = "", _tinNhan = "";

        string _dauFileLucNap = "";
        RosterEditSession _phienXungDot;
        string _phienCho, _canhBaoPhien;

        /// <summary>Canh chừng file đang mở bị sửa từ bên ngoài cửa sổ.</summary>
        readonly TheoDoiFile _theoDoi = new TheoDoiFile();

        /// <summary>Lời báo "file vừa bị sửa từ bên ngoài mà bạn đang có việc dở" — hiện tới khi tự tắt.</summary>
        string _canhBaoNgoai;

        Vector2 _cuonMa, _cuonFx, _cuonNoiDung, _cuonTuong;

        ConfigIssue _choXem;

        enum Lenh { Khong, ChonMa, DoiFile, NapLai, Gan, XoaMa, Luu, GiuBanDia, DungBanSuaDo }

        Lenh _xinLenh;
        string _xinFile;
        string _xinMa;

        /// <summary>Mã người dùng vừa bấm ở cột trái. Phải để dành tới cuối frame y như mọi lệnh khác:
        /// đổi mã là cả cột PHẢI đổi số ô vẽ ra (danh sách nơi dùng dài ngắn khác nhau, và "chưa chọn
        /// mã nào" thì cột phải chỉ có một dòng), mà cột phải được vẽ SAU cột trái trong cùng một
        /// frame — đúng công thức của lỗi "Getting control N's position in a group with only N
        /// controls".</summary>
        string _xinChonMa;

        int _xinTuong = -1;

        // ── Giao kèo với cửa sổ ──────────────────────────────────────────────────

        public string Title => "FX & Ngoại hình";

        public string MoTa => "Tra kho hình lính và kho hiệu ứng: mã nào có thật, mã nào đang được "
                            + "dùng ở đâu, và gán nhanh mã hình cho một tướng.";

        public bool Dirty => _mh != null && _mh.Dirty;

        /// <summary>File ĐANG mở — trùng với tab Tướng khi cả hai cùng ở roster.json, và đó chính là
        /// va chạm mà nút "Lưu tất cả" phải chặn.</summary>
        public string[] FileSeGhi => new[] { _file };

        /// <summary>Chưa có ngăn xếp hoàn tác — cùng lý do với tab Tướng, xem ghi chú ở đó.</summary>
        public string HoanTac()
            => "Tab này chưa có hoàn tác. Muốn bỏ hết thay đổi chưa lưu thì bấm \"Nạp lại từ đĩa\".";

        public bool Save(out string error)
        {
            if (_mh == null)
            {
                error = "chưa mở được file nào để gán mã hình nên không có gì để lưu.";
                return false;
            }

            // (b) đem ra tận đường ghi: tab Tướng sửa ĐÚNG những file này, nên "ai đó vừa sửa file"
            // rất có thể là chính người dùng ở tab bên cạnh năm giây trước.
            if (ConfigDocStore.FileDaDoiTuLucNap(_dir, _file, _dauFileLucNap))
            {
                error = $"KHÔNG ghi '{_file}': từ lúc tab này đọc nó tới giờ, file trên đĩa đã bị SỬA TỪ "
                      + "BÊN NGOÀI (tab Tướng cũng sửa file này, hoặc server ghi đè, hoặc git checkout). "
                      + "Ghi đè bây giờ là xoá việc của bên kia trong im lặng. Bấm \"Nạp lại từ đĩa\" "
                      + "rồi gán lại.";
                return false;
            }

            if (!ConfigDocStore.WriteJObject(_dir, _file, _mh.Doc, out error)) return false;

            _mh.MarkSaved();
            _dauFileLucNap = ConfigDocStore.DauFile(_dir, _file);
            DemLaiKho();                    // số chỗ dùng vừa đổi
            _loiLuu = "";
            return true;
        }

        /// <summary>Khay soát lỗi trỏ tới đây (mã hình không có trong kho): mở đúng mã ấy nếu đoán ra
        /// được từ câu lỗi, và luôn ghi lại lời nhắn.
        /// <para>Việc chọn mã phải ĐỂ DÀNH tới lần vẽ kế tiếp: người dùng bấm dòng lỗi lúc đang đứng
        /// ở tab khác, mà tab này chỉ gom kho mã ở lần vẽ đầu tiên của nó — làm ngay tại đây thì
        /// <see cref="_maLa"/> còn rỗng và không mã nào khớp cả.</para></summary>
        public void Reveal(ConfigIssue issue)
        {
            _choXem = issue;
            _choXemChuaXu = issue != null;
        }

        /// <summary>Còn một lời nhắn của khay soát lỗi chưa kịp đem ra chọn mã.</summary>
        bool _choXemChuaXu;

        /// <summary>Thử chọn đúng mã mà câu lỗi đang nói tới. Gọi ở đầu mỗi lần vẽ, SAU khi đã gom kho.
        /// <para>Đối chiếu với kho thật chứ không moi chuỗi trong ngoặc ra dùng thẳng: câu lỗi là chữ
        /// cho người đọc, không phải một định dạng để máy bóc.</para></summary>
        void ThuChonTheoLoi()
        {
            if (!_choXemChuaXu) return;
            _choXemChuaXu = false;
            if (_choXem == null || string.IsNullOrEmpty(_choXem.Message)) return;

            foreach (var ma in _maLa)
                if (_choXem.Message.Contains("'" + ma + "'")) { ChonMa(ma); return; }
            foreach (var ma in _kho)
                if (_choXem.Message.Contains("'" + ma + "'")) { ChonMa(ma); return; }
        }

        // ── (a) Sống qua lần Unity nạp lại miền ứng dụng ─────────────────────────

        public string LuuPhien() => RosterEditSession.Pack(_mh, _maDangChon, _dauFileLucNap);

        public void KhoiPhucPhien(string phien) => _phienCho = phien;

        void ApPhienDaCat()
        {
            var p = RosterEditSession.Unpack(_phienCho);
            _phienCho = null;
            if (p == null) return;

            if (!string.Equals(p.File, _file, StringComparison.OrdinalIgnoreCase)) MoFile(p.File);

            if (p.FileDaDoiTuBenNgoai(_dauFileLucNap))
            {
                _phienXungDot = p;
                return;
            }
            ApPhien(p, false);
        }

        void ApPhien(RosterEditSession p, bool deLenBanDia)
        {
            var m = p.DungLaiMoHinh();
            if (m == null)
            {
                _canhBaoPhien = "Unity vừa biên dịch lại script. Bản gán dở ĐÃ được giữ lại nhưng không "
                              + "dựng lại nổi (nội dung trong khe phiên đã hỏng) — thứ đang hiện là bản "
                              + "TRÊN ĐĨA. Kiểm lại file trước khi bấm Lưu.";
                return;
            }

            _mh = m;
            // Ô lọc của tab này chính là MÃ ĐANG CHỌN — gói nhờ khe ấy để khỏi phải bày ra một khe
            // phiên thứ hai cho đúng một chuỗi.
            ChonMa(p.Loc ?? "");
            _canhBaoPhien = deLenBanDia
                ? $"Bạn đã chọn DÙNG LẠI bản gán dở của \"{_file}\". Bản trên đĩa đang KHÁC — lần bấm Lưu "
                + "tới sẽ ĐÈ LÊN nó (bản cũ vẫn còn ở file .bak cạnh đó)."
                : $"Unity vừa biên dịch lại script. Bản gán dở của \"{_file}\" đã được khôi phục và vẫn "
                + "đang ở trạng thái CHƯA LƯU — bấm Lưu mới ra tới đĩa.";
        }

        // ── Vẽ ───────────────────────────────────────────────────────────────────

        public void Draw(CtxdWorkbench w)
        {
            NapNeuCan(w.DataDir);
            ThuChonTheoLoi();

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

            EditorGUILayout.BeginHorizontal();
            VeCotKho();
            VeCotPhai();
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_loiLuu)) EditorGUILayout.HelpBox(_loiLuu, MessageType.Error);
            if (!string.IsNullOrEmpty(_tinNhan)) EditorGUILayout.HelpBox(_tinNhan, MessageType.Info);

            if (_xinLenh != Lenh.Khong)
            {
                var lenh = _xinLenh;
                _xinLenh = Lenh.Khong;
                LamLenh(lenh);
            }
        }

        void VeKhungXungDot()
        {
            if (_phienXungDot == null) return;

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                $"XUNG ĐỘT: trong lúc Unity biên dịch lại, file {_file} trên đĩa đã bị SỬA TỪ BÊN NGOÀI "
                + "(tab Tướng, server ghi đè, git checkout, hay ai đó mở cùng dự án).\n\n"
                + "• Bản TRÊN ĐĨA: đang hiện trên màn hình.\n"
                + "• Bản GÁN DỞ của bạn: đã giữ lại, CHƯA mất.\n\n"
                + "Công cụ KHÔNG tự chọn hộ: đường nào cũng bỏ đi việc của một bên.",
                MessageType.Warning);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Giữ bản trên đĩa",
                    "Bỏ bản gán dở, dùng thứ đang có trên đĩa."), GUILayout.Width(150f)))
                _xinLenh = Lenh.GiuBanDia;
            if (GUILayout.Button(new GUIContent("Dùng lại bản gán dở của tôi",
                    "Khôi phục thứ bạn đang sửa. Lần bấm Lưu tới sẽ ĐÈ lên bản trên đĩa."),
                    GUILayout.Width(220f)))
                _xinLenh = Lenh.DungBanSuaDo;
            EditorGUILayout.EndHorizontal();
        }

        // ── Cột trái: hai cái kho ────────────────────────────────────────────────

        void VeCotKho()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(CotTrai));

            EditorGUILayout.LabelField(new GUIContent($"MÃ HÌNH LÍNH ({_kho.Count})",
                "Mỗi mã là một file unit_<mã>.asset trong kho art. Đây CHÍNH LÀ danh sách mà bộ soát "
                + "lỗi coi là hợp lệ và ô nhập VisualId cho chọn — cùng một nguồn."),
                EditorStyles.boldLabel);

            if (_kho.Count == 0)
                EditorGUILayout.HelpBox("Chưa gom được kho hình lính (thư mục art không còn ở chỗ cũ?). "
                                      + "Không có nghĩa là không có mã nào hợp lệ.", MessageType.Warning);

            _cuonMa = EditorGUILayout.BeginScrollView(_cuonMa, GUILayout.Height(CaoDanhSachMa));
            foreach (var ma in _kho) VeMotMa(ma, false);
            foreach (var ma in _maLa) VeMotMa(ma, true);
            EditorGUILayout.EndScrollView();

            if (_maLa.Count > 0)
                EditorGUILayout.HelpBox(
                    _maLa.Count + " mã đang được dùng trong dữ liệu mà kho art KHÔNG có. Lính khai mã "
                    + "đó sẽ hiện ra bằng hình gì là chuyện không ai đoán được — thường là gõ sai số.",
                    MessageType.Warning);

            EditorGUILayout.Space(6f);
            VeKhoFx();

            EditorGUILayout.EndVertical();
        }

        void VeMotMa(string ma, bool la)
        {
            int n;
            _dem.TryGetValue(ma, out n);

            EditorGUILayout.BeginHorizontal();
            bool dangChon = string.Equals(ma, _maDangChon, StringComparison.OrdinalIgnoreCase);
            var nhan = new GUIContent((la ? "⚠ " : "") + ma + "   —   " + SoChoDung(n),
                                      la ? "Mã này KHÔNG có trong kho art." : "unit_" + ma + ".asset");
            if (GUILayout.Toggle(dangChon, nhan, EditorStyles.miniButton) && !dangChon)
            {
                _xinChonMa = ma;
                _xinLenh = Lenh.ChonMa;
            }

            if (!la && GUILayout.Button(new GUIContent("→", "Chỉ file này ra trong cửa sổ Project"),
                                        GUILayout.Width(24f)))
                ChiRa("Assets/" + CtxdWorkbench.ThuMucNgoaiHinh + "/unit_" + ma + ".asset");
            EditorGUILayout.EndHorizontal();
        }

        static string SoChoDung(int n) => n == 0 ? "chưa ai dùng" : n + " chỗ dùng";

        void VeKhoFx()
        {
            EditorGUILayout.LabelField(new GUIContent($"PREFAB HIỆU ỨNG ({_khoFx.Count})",
                "Kho FX dựng sẵn dưới Assets/" + ThuMucFx + ". Danh sách này để TRA CỨU: chưa có "
                + "trường config nào trỏ tới prefab, chúng được mã nguồn gọi thẳng."),
                EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Lọc", GUILayout.Width(24f));
            _locFx = EditorGUILayout.TextField(_locFx ?? "");
            EditorGUILayout.EndHorizontal();

            // Chốt ô lọc ở sự kiện Layout rồi bám theo: gõ một chữ mà số dòng đổi ngay giữa frame là
            // lỗi "Getting control N's position in a group with only N controls".
            if (Event.current.type == EventType.Layout) _locFxVe = _locFx;

            var hien = new List<string>();
            string t = (_locFxVe ?? "").Trim();
            foreach (var f in _khoFx)
            {
                if (t.Length > 0 && f.IndexOf(t, StringComparison.OrdinalIgnoreCase) < 0) continue;
                hien.Add(f);
                if (hien.Count >= SoDongFxToiDa) break;
            }

            _cuonFx = EditorGUILayout.BeginScrollView(_cuonFx, GUILayout.Height(CaoDanhSachFx));
            foreach (var f in hien)
                if (GUILayout.Button(new GUIContent(f, "Bấm để chỉ ra trong cửa sổ Project"),
                                     EditorStyles.miniButton))
                    ChiRa("Assets/" + ThuMucFx + "/" + f);
            EditorGUILayout.EndScrollView();

            if (hien.Count >= SoDongFxToiDa)
                GUILayout.Label($"(chỉ hiện {SoDongFxToiDa} dòng đầu — gõ vào ô Lọc để thu hẹp)",
                                EditorStyles.miniLabel);
        }

        /// <summary>Chọn asset trong cửa sổ Project. Không xem trước ảnh (chủ dự án đã chốt), nhưng
        /// chỉ đúng file ra thì rẻ và tiết kiệm được một vòng đi tìm trong cây thư mục.</summary>
        static void ChiRa(string duong)
        {
            var o = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(duong);
            if (o == null) return;
            EditorGUIUtility.PingObject(o);
            Selection.activeObject = o;
        }

        // ── Cột phải: nơi dùng + gán nhanh ───────────────────────────────────────

        void VeCotPhai()
        {
            EditorGUILayout.BeginVertical();

            if (string.IsNullOrEmpty(_maDangChon))
            {
                EditorGUILayout.HelpBox("Bấm một mã hình ở cột bên trái để xem nó đang được dùng ở đâu, "
                                      + "và để gán nhanh nó cho một tướng.", MessageType.None);
                if (_choXem != null)
                    EditorGUILayout.HelpBox("Khay soát lỗi trỏ tới:\n" + _choXem.File + " : " + _choXem.Path
                                          + "\n" + _choXem.Message, MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.LabelField("Mã hình: " + _maDangChon, EditorStyles.boldLabel);
            VeNoiDung();
            EditorGUILayout.Space(8f);
            VeGanNhanh();

            EditorGUILayout.EndVertical();
        }

        void VeNoiDung()
        {
            GUILayout.Label(_noiDung.Count == 0
                ? "Chưa chỗ nào dùng mã này."
                : $"Đang dùng ở {_noiDung.Count} chỗ:", EditorStyles.miniLabel);

            if (_fileHong.Count > 0)
                EditorGUILayout.HelpBox(
                    "Có " + _fileHong.Count + " file KHÔNG đọc được (" + string.Join(", ", _fileHong.ToArray())
                    + ") — con số bên trên chưa tính chúng, nên đừng dựa hẳn vào nó.",
                    MessageType.Warning);

            if (_noiDung.Count == 0) return;

            _cuonNoiDung = EditorGUILayout.BeginScrollView(_cuonNoiDung, GUILayout.Height(110f));
            foreach (var n in _noiDung) GUILayout.Label(new GUIContent("• " + n, n), EditorStyles.miniLabel);
            EditorGUILayout.EndScrollView();
        }

        void VeGanNhanh()
        {
            EditorGUILayout.LabelField(new GUIContent("Gán nhanh cho một tướng",
                "Ô mã hình của Ô ĐỘI HÌNH (cell.VisualId) thì sửa ở tab Xếp Đội Hình — nó thuộc về "
                + "đội hình chứ không thuộc về tướng."), EditorStyles.boldLabel);

            // Chọn file đích
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("File", "roster.json là sổ tướng dùng chung; mỗi file kịch "
                + "bản có danh sách tướng RIÊNG của màn đó."), GUILayout.Width(34f));

            var ten = _cacFile.Count > 0 ? _cacFile.ToArray() : new[] { _file };
            int i = Array.IndexOf(ten, _file);
            EditorGUI.BeginChangeCheck();
            int moi = EditorGUILayout.Popup(Mathf.Max(i, 0), ten, GUILayout.Width(200f));
            if (EditorGUI.EndChangeCheck() && moi != i && moi >= 0 && moi < ten.Length)
            {
                _xinFile = ten[moi];
                _xinLenh = Lenh.DoiFile;    // (c) đổi file là chỗ THẬT SỰ mất bản gán dở → hỏi
            }

            if (GUILayout.Button(new GUIContent("Nạp lại từ đĩa",
                    "Vứt bản đang gán và đọc lại file. Sẽ hỏi nếu còn thay đổi chưa lưu."),
                    GUILayout.Width(110f)))
                _xinLenh = Lenh.NapLai;
            EditorGUILayout.EndHorizontal();

            if (_mh == null)
            {
                EditorGUILayout.HelpBox(string.IsNullOrEmpty(_loiNap) ? "chưa mở được file này."
                                                                      : _loiNap, MessageType.Error);
                return;
            }

            // Ô mã hình nào — DANH SÁCH LẤY TỪ BẢNG MÔ TẢ, không gõ tay ở đây.
            var oMa = FxEditModel.TruongMaHinhCua("general");
            if (oMa.Count == 0)
            {
                EditorGUILayout.HelpBox("Bảng mô tả không khai ô mã hình nào cho tướng.", MessageType.Error);
                return;
            }
            _oMaHinh = Mathf.Clamp(_oMaHinh, 0, oMa.Count - 1);

            var nhanO = new GUIContent[oMa.Count];
            for (int k = 0; k < oMa.Count; k++)
                nhanO[k] = new GUIContent(oMa[k].Name, FieldEditModel.ChuGiai(oMa[k]));

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Ô", GUILayout.Width(34f));
            _oMaHinh = EditorGUILayout.Popup(GUIContent.none, _oMaHinh, nhanO, GUILayout.Width(200f));
            EditorGUILayout.EndHorizontal();

            VeDanhSachTuong(oMa[_oMaHinh]);

            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            // Để dành tới cuối frame như mọi lệnh khác: một lần Lưu HỎNG sinh thêm một khung báo lỗi
            // ở cuối tab, mà khung ấy chưa được đo ở lượt bố cục của frame này.
            using (new EditorGUI.DisabledScope(!Dirty))
                if (GUILayout.Button("Lưu", GUILayout.Width(60f))) _xinLenh = Lenh.Luu;
            GUILayout.Label(new GUIContent(
                "Lần Lưu sẽ XẾP LẠI ĐỊNH DẠNG cả file (nội dung không đổi; bản cũ giữ ở .bak).",
                "Công cụ dựng lại file từ cây JSON nên nó xếp theo lối chung. Nội dung không suy suyển, "
                + "và bản trước khi ghi luôn còn ở file .bak cạnh đó."), EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Mỗi tướng một dòng, kèm mã ĐANG khai ở ô đang chọn và một nút gán. Hiện giá trị
        /// đang khai ngay tại dòng vì nếu không thì người dùng phải mở tab Tướng ra soi từng cái để
        /// biết mình sắp đè lên cái gì.</summary>
        void VeDanhSachTuong(FieldSpec o)
        {
            _cuonTuong = EditorGUILayout.BeginScrollView(_cuonTuong, GUILayout.Height(200f));

            string mangTruoc = null;
            for (int i = 0; i < _mh.Tuong.Count; i++)
            {
                var muc = _mh.Tuong[i];
                if (!string.Equals(mangTruoc, muc.Mang, StringComparison.Ordinal))
                {
                    mangTruoc = muc.Mang;
                    GUILayout.Label(muc.Mang, EditorStyles.boldLabel);
                }

                string dangCo = FieldEditModel.LayChu(muc.Obj, o);
                bool trungMa = string.Equals(dangCo, _maDangChon, StringComparison.OrdinalIgnoreCase);

                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent(muc.Nhan, muc.Duong), GUILayout.Width(160f));
                GUILayout.Label(new GUIContent(
                    string.IsNullOrEmpty(dangCo) ? "(chưa khai)" : (trungMa ? "● " : "") + dangCo,
                    string.IsNullOrEmpty(dangCo)
                        ? "Chưa khai — game dùng mặc định: " + (o.Default ?? "")
                        : "Đang khai: " + dangCo), GUILayout.Width(110f));

                using (new EditorGUI.DisabledScope(trungMa))
                    if (GUILayout.Button(new GUIContent("Gán",
                            "Đặt " + o.Name + " của tướng này thành \"" + _maDangChon + "\"."),
                            GUILayout.Width(46f)))
                    { _xinTuong = i; _xinMa = _maDangChon; _xinLenh = Lenh.Gan; }

                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(dangCo)))
                    if (GUILayout.Button(new GUIContent("✕",
                            "Bỏ hẳn " + o.Name + " khỏi tướng này — quay về mặc định."),
                            GUILayout.Width(24f)))
                    { _xinTuong = i; _xinLenh = Lenh.XoaMa; }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
        }

        // ── Việc người dùng vừa bấm ──────────────────────────────────────────────

        void LamLenh(Lenh lenh)
        {
            switch (lenh)
            {
                case Lenh.ChonMa:
                    ChonMa(_xinChonMa);
                    _xinChonMa = null;
                    return;

                case Lenh.DoiFile:
                    if (DuocPhepRoiTaiLieu()) MoFile(_xinFile);
                    _xinFile = null;
                    return;

                case Lenh.NapLai:
                    if (DuocPhepRoiTaiLieu()) MoFile(_file);
                    return;

                case Lenh.Gan: Gan(_xinMa); return;
                case Lenh.XoaMa: Gan(""); return;

                case Lenh.Luu:
                {
                    string loi;
                    _loiLuu = Save(out loi) ? "" : loi;
                    if (string.IsNullOrEmpty(_loiLuu)) _tinNhan = "Đã lưu.";
                    return;
                }

                case Lenh.GiuBanDia:
                    _phienXungDot = null;
                    _canhBaoPhien = "Đã bỏ bản gán dở và giữ nguyên bản trên đĩa.";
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

        void Gan(string ma)
        {
            int i = _xinTuong;
            _xinTuong = -1;
            if (_mh == null || i < 0 || i >= _mh.Tuong.Count) return;

            var oMa = FxEditModel.TruongMaHinhCua("general");
            if (oMa.Count == 0) return;
            var o = oMa[Mathf.Clamp(_oMaHinh, 0, oMa.Count - 1)];
            var muc = _mh.Tuong[i];

            string loi;
            bool doi = FxEditModel.Gan(muc.Obj, o, ma, out loi);
            if (!string.IsNullOrEmpty(loi)) { _loiLuu = loi; return; }
            if (!doi) return;               // vốn đã như vậy: đừng bật cờ "chưa lưu" vô cớ

            _mh.DanhDauSua();
            _loiLuu = "";
            _tinNhan = string.IsNullOrEmpty(ma)
                ? $"Đã bỏ {o.Name} của \"{muc.Nhan}\" — chưa ra tới đĩa, bấm Lưu mới ghi."
                : $"Đã đặt {o.Name} của \"{muc.Nhan}\" thành \"{ma}\" — chưa ra tới đĩa, bấm Lưu mới ghi.";
        }

        /// <summary>(c) Hỏi trước khi vứt bản gán dở — chỗ DUY NHẤT trong tab mà dữ liệu chưa lưu thật
        /// sự biến mất. Đổi mã đang chọn hay đổi ô mã hình thì không mất gì.</summary>
        bool DuocPhepRoiTaiLieu()
        {
            if (!Dirty) return true;
            int chon = EditorUtility.DisplayDialogComplex("Còn thay đổi chưa lưu",
                $"\"{_file}\" còn mã hình vừa gán mà chưa ghi ra đĩa. Rời khỏi nó là mất hẳn.",
                "Lưu rồi chuyển", "Ở lại", "Bỏ thay đổi");

            if (chon == 1) return false;
            if (chon != 0) return true;                 // 2 = bỏ thay đổi

            string loi;
            if (Save(out loi)) return true;
            _loiLuu = loi;                              // lưu hỏng thì Ở LẠI
            return false;
        }

        // ── Nạp ──────────────────────────────────────────────────────────────────

        /// <summary>Gom kho và đọc file nếu chưa làm, hoặc nếu file trên đĩa vừa bị người khác sửa.
        /// <para>Tab Tướng sửa ĐÚNG những file này, nên "ai đó vừa sửa file" rất có thể là chính
        /// người dùng ở tab bên cạnh. Đang có gán dở chưa lưu thì KHÔNG tự nạp lại — chỉ kêu lên.</para></summary>
        void NapNeuCan(string dir)
        {
            if (_daThuNap && string.Equals(_dir, dir, StringComparison.Ordinal))
            {
                if (_theoDoi.DaDoi(_dir, _file, _dauFileLucNap) == null) return;
                if (Dirty)
                {
                    _canhBaoNgoai = TheoDoiFile.CauCanhBao(_file);
                    return;
                }
            }
            _dir = dir;
            _daThuNap = true;
            _canhBaoNgoai = null;
            _phienXungDot = null;
            _loiLuu = _tinNhan = "";

            DoKho();
            DoKhoFx();
            DemLaiKho();

            _cacFile.Clear();
            List<string> hong;
            _cacFile.AddRange(RosterEditModel.FileCoTuong(ConfigDocStore.DocMoiFileJson(dir, out hong)));
            if (!_cacFile.Contains(_file) && _cacFile.Count > 0) _file = _cacFile[0];

            MoFile(_file);
            ApPhienDaCat();          // đè lên file mặc định ở trên nếu có việc đang làm dở
        }

        void MoFile(string file)
        {
            if (string.IsNullOrEmpty(file)) return;
            _file = file;
            _loiLuu = "";

            string json = ConfigDocStore.Read(_dir, file);
            _mh = json == null ? null : RosterEditModel.Open(file, json, out _loiNap);
            if (json == null) _loiNap = $"không đọc được '{file}' trong '{_dir}'.";
            _dauFileLucNap = ConfigDocStore.DauFile(_dir, file);
            _theoDoi.DatLai();
        }

        void DoKho()
        {
            _kho.Clear();
            var co = CtxdWorkbench.KhoNgoaiHinh();
            if (co == null) return;
            _kho.AddRange(co);
            _kho.Sort(SoTruocChuSau);
        }

        /// <summary>Mã hình phần lớn là số ("2", "10", "1001") nên xếp theo bảng chữ cái ra
        /// 10 &lt; 1001 &lt; 2 — đọc rất khó chịu. Số thì xếp theo GIÁ TRỊ, phần còn lại theo chữ cái
        /// và đứng sau.</summary>
        static int SoTruocChuSau(string a, string b)
        {
            long x, y;
            bool sa = long.TryParse(a, out x), sb = long.TryParse(b, out y);
            if (sa && sb) return x.CompareTo(y);
            if (sa != sb) return sa ? -1 : 1;
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        void DoKhoFx()
        {
            _khoFx.Clear();
            string goc = Path.Combine(Application.dataPath, ThuMucFx);
            if (!Directory.Exists(goc)) return;

            foreach (string f in Directory.GetFiles(goc, "*.prefab", SearchOption.AllDirectories))
                _khoFx.Add(f.Substring(goc.Length + 1).Replace('\\', '/'));
            _khoFx.Sort(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Đếm lại "mã nào đang dùng ở mấy chỗ" trên TOÀN BỘ thư mục dữ liệu. Đắt hơn hẳn một
        /// lần vẽ nên chỉ gọi lúc nạp và ngay sau khi Lưu — không gọi trong <c>OnGUI</c>.</summary>
        void DemLaiKho()
        {
            List<string> hong;
            var cacFile = ConfigDocStore.DocMoiFileJson(_dir, out hong);
            _dem = FxEditModel.DemNoiDung(cacFile);

            _fileHong.Clear();
            _fileHong.AddRange(hong);

            _maLa.Clear();
            var co = CtxdWorkbench.KhoNgoaiHinh();
            if (co != null) _maLa.AddRange(FxEditModel.MaLaDangDung(cacFile, co));

            ChonMa(_maDangChon);
        }

        void ChonMa(string ma)
        {
            _maDangChon = ma ?? "";
            _noiDung.Clear();
            if (string.IsNullOrEmpty(_maDangChon)) return;

            List<string> hong;
            _noiDung.AddRange(FxEditModel.TimNoiDung(ConfigDocStore.DocMoiFileJson(_dir, out hong),
                                                     _maDangChon));
        }
    }
}

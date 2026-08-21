using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Ctxd.Config;

namespace Ctxd.EditorTools
{
    /// <summary>
    /// Giao kèo của một tab trong Bàn Công Cụ. Cửa sổ chỉ biết bốn hàm này, nên thêm tab mới là
    /// thêm MỘT file, không phải sửa cửa sổ.
    /// <para>Tab chỉ được VẼ và GỌI: mọi phép toán, mọi luật, mọi lần chạm đĩa phải nằm ở lớp thuần
    /// C# đã có test (<see cref="FormationEditModel"/>, <see cref="ConfigDocStore"/>,
    /// <see cref="ConfigValidator"/>) — mã <c>OnGUI</c> gần như không kiểm thử tự động được.</para>
    /// </summary>
    public interface IWorkbenchTab
    {
        /// <summary>Nhãn trên nút tab.</summary>
        string Title { get; }

        /// <summary>MỘT DÒNG nói tab này làm gì, cho ô lớn ở trang chào. Đây là câu đầu tiên người
        /// được bàn giao đọc, nên viết cho người KHÔNG biết lập trình.</summary>
        string MoTa { get; }

        /// <summary>Có sửa đổi chưa ghi ra đĩa hay không — cửa sổ dùng để bật chỉ báo "● chưa lưu".</summary>
        bool Dirty { get; }

        void Draw(CtxdWorkbench w);

        /// <summary>Lùi một bước (Ctrl+Z). Trả về <c>null</c>/"" khi đã lùi xong; ngược lại là câu
        /// giải thích VÌ SAO không lùi được, để cửa sổ hiện lên.
        /// <para>Trả về câu chữ chứ không phải <c>false</c> là cố ý: "bấm Ctrl+Z mà không có gì xảy
        /// ra" là lúc người dùng đinh ninh mình vừa lùi được một bước, và hai lý do "hết bước rồi"
        /// với "tab này chưa có hoàn tác" dẫn tới hai việc phải làm khác hẳn nhau.</para></summary>
        string HoanTac();

        /// <summary>Ghi phần dữ liệu của tab. false + <paramref name="error"/> nói rõ vì sao;
        /// "lưu thất bại" trong im lặng đúng là căn bệnh mà cả công cụ này sinh ra để chữa.</summary>
        bool Save(out string error);

        /// <summary>Những file <see cref="Save"/> sẽ ghi, tính theo trạng thái HIỆN TẠI của tab (tab
        /// Màn Chơi đổi file kịch bản theo màn đang mở, nên danh sách này thay đổi trong lúc dùng).
        ///
        /// <para>Có mặt để nút "Lưu tất cả" ở trang chào biết trước hai tab có đụng nhau không. Hai
        /// tab cùng sửa dở một file thì ghi lần lượt là bản sau xoá bản trước — xem
        /// <see cref="LuuTatCa.VaCham"/> để biết vì sao phải chặn trước khi ghi cái đầu tiên.</para></summary>
        string[] FileSeGhi { get; }

        /// <summary>Người dùng bấm vào một dòng trong khay soát lỗi: đưa con mắt tới đúng chỗ sai.</summary>
        void Reveal(ConfigIssue issue);

        /// <summary>Gói việc đang làm dở thành MỘT chuỗi, để nó sống qua lần Unity nạp lại miền ứng
        /// dụng. <c>null</c> = không có gì đáng giữ.
        /// <para>Không phải chuyện hiếm mà là chuyện HÀNG NGÀY: mỗi lần biên dịch lại script — sửa
        /// một dòng C#, hay chỉ cần Unity nhập lại asset — là mọi đối tượng C# trong Editor bị vứt
        /// đi và dựng lại. Không có hàm này thì hai mươi phút xếp quân bay mất không một lời.</para></summary>
        string LuuPhien();

        /// <summary>Nhận lại chuỗi của lần trước. Tab chỉ nên CẤT nó rồi áp dụng khi đã nạp xong dữ
        /// liệu — <c>OnEnable</c> chạy trước cả lần vẽ đầu tiên, lúc tab chưa đọc file.</summary>
        void KhoiPhucPhien(string phien);
    }

    /// <summary>
    /// Khung cửa sổ config: 4 tab, nút Soát lỗi, nút Lưu, và khay lỗi dưới đáy.
    /// <para>Cửa sổ này cố ý MỎNG. Nó không biết một luật dữ liệu nào — khay lỗi gọi thẳng
    /// <see cref="ConfigValidator.Validate"/>, phần gom file gọi
    /// <see cref="ConfigDocStore.LoadForValidation"/>. Viết một luật ở đây là tạo ra bản thứ hai
    /// lệch với bản có test, và bản lệch bao giờ cũng là bản người dùng tin nhầm.</para>
    /// </summary>
    public sealed class CtxdWorkbench : EditorWindow
    {
        const string MenuPath = "CTXD/Bàn Công Cụ";
        const string TitleText = "Bàn Công Cụ";

        /// <summary>Kho ngoại hình thật, để bộ soát lỗi bắt được VisualId trỏ vào hình không tồn tại.
        /// Đường dẫn ghi trong bảng mô tả của trường VisualId — art dời chỗ thì sửa cả hai nơi.
        /// <para>Tab FX cũng cần nó để chỉ đúng file <c>unit_&lt;mã&gt;.asset</c> ra trong cửa sổ
        /// Project, nên khai một chỗ ở đây thay vì gõ lại đường dẫn ấy trong tab.</para></summary>
        internal const string ThuMucNgoaiHinh = "Ctxd/Sample/Visuals";

        /// <summary>Giá trị của <see cref="_tab"/> nghĩa là "đang ở TRANG CHÀO", không ở tab nào.
        /// Đây là thứ người được bàn giao nhìn thấy ĐẦU TIÊN khi mở cửa sổ lần đầu.</summary>
        const int TrangChao = -1;

        IWorkbenchTab[] _tabs;
        int _tab = TrangChao;

        string _dataDir = "";

        /// <summary>Thư mục dò tự động — chỗ "Về mặc định" quay về, và mốc để biết người dùng có
        /// đang trỏ đi chỗ khác hay không. Dò một lần lúc mở chứ không dò lại mỗi frame.</summary>
        string _thuMucMacDinh = "";

        /// <summary>Câu giải thích khi lựa chọn đã lưu KHÔNG dùng được nữa (thư mục bị xoá, đổi tên,
        /// ổ mạng rút ra). Phải nói ra chứ không âm thầm quay về mặc định: người dùng sửa cả buổi
        /// vào một thư mục, rồi mở lại thấy dữ liệu cũ mà không hiểu công của mình đi đâu.</summary>
        string _canhBaoThuMuc = "";

        readonly List<ConfigIssue> _issues = new List<ConfigIssue>();
        bool _daSoat;                       // phân biệt "chưa soát lần nào" với "soát rồi, sạch"
        string _loiLuu = "";

        Vector2 _cuonThan, _cuonKhay;

        [MenuItem(MenuPath)]
        public static void Mo()
        {
            var w = GetWindow<CtxdWorkbench>();
            w.Show();
        }

        /// <summary>Thư mục dữ liệu đang dùng ("" nếu chưa dò ra). Tab đọc/ghi file phải lấy từ đây
        /// chứ không tự dò lại — hai đường dẫn khác nhau trong cùng một cửa sổ là lỗi không ai hiểu nổi.</summary>
        public string DataDir => _dataDir;

        /// <summary>Danh sách phát hiện của lần soát gần nhất.</summary>
        public IReadOnlyList<ConfigIssue> Issues => _issues;

        void OnEnable()
        {
            // Đặt ở OnEnable chứ không ở hàm mở menu: cửa sổ còn được Unity dựng lại sau mỗi lần
            // biên dịch lại, và được mở thẳng bằng GetWindow trong kịch bản kiểm chứng.
            titleContent = new GUIContent(TitleText);
            minSize = new Vector2(900f, 600f);
            saveChangesMessage = "Bàn Công Cụ còn thay đổi chưa ghi ra đĩa. Lưu lại trước khi đóng?";
            _thuMucMacDinh = DoThuMucDuLieu();
            _dataDir = ThuMucLucMo();
            if (_tabs == null) _tabs = TaoCacTab();

            // Nhận lại việc đang làm dở của TRƯỚC lần nạp miền ứng dụng. Trường thường của C# không
            // sống qua đó được — cả mảng _tabs cũng vừa bị vứt đi và dựng lại ngay ở trên.
            // Mặc định là TRANG CHÀO: lần mở đầu tiên phải là màn hình giải thích, không phải một
            // tab bất kỳ mà người mới không hiểu mình đang nhìn cái gì.
            _tab = SessionState.GetInt(KhoaTab, TrangChao);
            if (_tab < TrangChao || _tab >= _tabs.Length) _tab = TrangChao;
            for (int i = 0; i < _tabs.Length; i++)
                _tabs[i].KhoiPhucPhien(SessionState.GetString(KhoaPhien(i), ""));
        }

        /// <summary>Unity gọi ngay TRƯỚC khi nạp lại miền ứng dụng (và khi đóng cửa sổ). Đây là lần
        /// cuối cùng mã của ta còn chạy được, nên phải gói mọi thứ đang dở tại đây.
        /// <para><c>SessionState</c> chứ không phải <c>EditorPrefs</c>: nó sống đúng một phiên Unity
        /// rồi tự mất. Một bản nháp cũ từ tuần trước bật lên đè cái người ta đang làm còn tệ hơn là
        /// không giữ gì.</para></summary>
        void OnDisable()
        {
            if (_tabs == null) return;
            SessionState.SetInt(KhoaTab, _tab);
            for (int i = 0; i < _tabs.Length; i++)
                SessionState.SetString(KhoaPhien(i), _tabs[i].LuuPhien() ?? "");
        }

        const string KhoaTab = "Ctxd.Workbench.Tab";
        static string KhoaPhien(int i) => "Ctxd.Workbench.Phien." + i;

        /// <summary>Unity gọi khi người dùng đóng cửa sổ lúc <see cref="EditorWindow.hasUnsavedChanges"/>
        /// đang bật và họ chọn "Lưu". Ném lỗi khi ghi hỏng là CỐ Ý: Unity giữ cửa sổ lại thay vì đóng
        /// đi kèm theo dữ liệu, đúng thứ ta muốn.</summary>
        public override void SaveChanges()
        {
            var hong = new List<string>();
            foreach (var t in _tabs)
            {
                if (!t.Dirty) continue;
                string loi;
                if (!t.Save(out loi)) hong.Add(t.Title + ": " + loi);
            }
            if (hong.Count > 0)
            {
                _loiLuu = string.Join("\n", hong);
                throw new System.Exception("không lưu được — " + _loiLuu);
            }
            base.SaveChanges();     // BẮT BUỘC: nó mới là chỗ tắt hasUnsavedChanges
            Soat();
        }

        /// <summary>Bốn tab của bản thiết kế. <b>Thứ tự PHẢI khớp với <see cref="TabBanCongCu"/></b> —
        /// bộ định tuyến khay lỗi trả về đúng những con số ấy làm chỉ số của mảng này.</summary>
        static IWorkbenchTab[] TaoCacTab()
            => new IWorkbenchTab[]
            {
                new TabFormation(),     // TabBanCongCu.DoiHinh  = 0
                new TabGeneral(),       // TabBanCongCu.Tuong    = 1
                new TabStage(),         // TabBanCongCu.ManChoi  = 2
                new TabFx(),            // TabBanCongCu.Fx       = 3
            };

        void OnGUI()
        {
            if (_tabs == null) _tabs = TaoCacTab();

            // Bật cơ chế sẵn có của Unity: có cờ này thì đóng cửa sổ sẽ HỎI chứ không lặng lẽ vứt.
            // Đặt mỗi frame vì nó rẻ và vì không có một chỗ nào khác biết chắc khi nào cờ bẩn đổi.
            hasUnsavedChanges = CoTabBan();

            // Cờ này bắt cửa sổ vẽ lại theo từng điểm ảnh con trỏ đi qua — nghe thì phí, nhưng KHÔNG
            // CÓ NÓ THÌ CHÚ GIẢI KHÔNG BAO GIỜ HIỆN. Unity chỉ bung tooltip khi thấy chuột đứng trong
            // ô lúc VẼ, mà không có sự kiện chuột-di-chuyển thì cửa sổ chẳng vẽ lại lần nào lúc rê.
            // Trước đây chỉ bật ở trang chào (cho ô lớn sáng lên), nên toàn bộ 96 dòng mô tả tiếng
            // Việt của bảng mô tả nằm chết trong file: người dùng rê chuột cả ngày cũng không thấy
            // gì. Đây chính là thứ Inspector của Unity vẫn làm suốt; nếu sân đội hình có lúc thấy ì
            // thì đổi lại thành "bật ở mọi tab TRỪ tab đội hình", đừng tắt hẳn.
            wantsMouseMove = true;

            BatPhimTat();

            VeThanhTren();
            VeDongDuLieu();

            _cuonThan = EditorGUILayout.BeginScrollView(_cuonThan, GUILayout.ExpandHeight(true));
            if (_tab == TrangChao) VeTrangChao();
            else _tabs[_tab].Draw(this);
            EditorGUILayout.EndScrollView();

            VeKhayLoi();

            LamViecPhimTat();
            DoiTabNeuXin();
        }

        /// <summary>Tab người dùng vừa bấm sang, ĐỔI Ở CUỐI frame. <see cref="KhongDoi"/> = không xin gì.
        /// <para>Đổi ngay giữa chừng thì nửa sau của lần vẽ này là của tab MỚI trong khi bố cục đã đo
        /// theo tab CŨ — trang chào có bốn ô, một tab có hàng trăm, nên chênh lệch là chắc chắn và
        /// IMGUI kêu "Getting control N's position in a group with only N controls".</para></summary>
        const int KhongDoi = int.MinValue;

        int _xinTab = KhongDoi;

        void XinDoiTab(int tab)
        {
            if (tab != _tab) _xinTab = tab;
        }

        void DoiTabNeuXin()
        {
            if (_xinTab == KhongDoi) return;
            _tab = _xinTab;
            _xinTab = KhongDoi;
            Repaint();
        }

        // ── Phím tắt ─────────────────────────────────────────────────────────────
        //
        //  Bắt phím ở ĐẦU frame nhưng LÀM ở cuối frame. Lý do đúng như mọi chỗ khác trong bàn công
        //  cụ: hoàn tác đổi số ô vẽ ra, mà IMGUI đo bố cục ở sự kiện Layout rồi vẽ lại y hệt ở các
        //  sự kiện sau trong CÙNG một frame — sửa dữ liệu giữa chừng là "Getting control N's
        //  position in a group with only N controls" và cả lần vẽ bị bỏ dở.

        enum PhimTat { Khong, Luu, HoanTac }

        PhimTat _xinPhim;

        void BatPhimTat()
        {
            var e = Event.current;
            if (e == null || e.type != EventType.KeyDown) return;

            // Ctrl+S: nhận cả khi con trỏ đang nằm trong một ô nhập — không ô nhập nào của Unity
            // dùng tổ hợp này, và "gõ xong bấm Ctrl+S ngay" mới là thói quen thật của người dùng.
            if (e.keyCode == KeyCode.S && (e.control || e.command))
            {
                _xinPhim = PhimTat.Luu;
                e.Use();
                return;
            }

            // Ctrl+Z thì NGƯỢC LẠI: đang gõ trong ô nhập thì phím ấy là của ô nhập (hoàn tác chữ vừa
            // gõ), cướp nó đi là người dùng mất luôn cách sửa một chữ lỡ tay.
            if (e.keyCode == KeyCode.Z && (e.control || e.command) && GUIUtility.keyboardControl == 0)
            {
                _xinPhim = PhimTat.HoanTac;
                e.Use();
            }
        }

        void LamViecPhimTat()
        {
            if (_xinPhim == PhimTat.Khong) return;
            var phim = _xinPhim;
            _xinPhim = PhimTat.Khong;

            if (phim == PhimTat.Luu) { Luu(); return; }

            if (_tab == TrangChao)
            {
                ShowNotification(new GUIContent("Trang chào không có gì để hoàn tác"));
                return;
            }
            string vi_sao = _tabs[_tab].HoanTac();
            if (!string.IsNullOrEmpty(vi_sao)) ShowNotification(new GUIContent(vi_sao));
            Repaint();
        }

        // ── Trang chào ───────────────────────────────────────────────────────────

        /// <summary>Màn hình đầu tiên: bốn ô lớn dẫn vào bốn tab, mỗi ô một câu nói tab đó làm gì.
        /// <para>Không phải trang trí. Người được bàn giao mở cửa sổ này lần đầu mà thấy ngay một
        /// cái sân kẻ ô với ba chục cái nút thì họ đóng lại và quay về sửa JSON bằng Notepad — đúng
        /// thứ cả nhánh công cụ này sinh ra để thay thế.</para></summary>
        void VeTrangChao()
        {
            if (Event.current.type == EventType.MouseMove) Repaint();   // ô lớn sáng lên khi rê chuột tới

            EditorGUILayout.Space(10f);
            GUILayout.Label("Bàn Công Cụ Config", TieuDeStyle);
            GUILayout.Label(
                "Sửa mọi thứ trong Server/data mà không phải gõ JSON. Chọn một việc để bắt đầu — "
                + "mọi tab đều có nút Lưu riêng, và mọi lần Lưu đều để lại bản lùi .bak cạnh file.",
                MoTaStyle);
            EditorGUILayout.Space(12f);

            for (int i = 0; i < _tabs.Length; i++) VeOTrangChao(i);

            EditorGUILayout.Space(14f);
            EditorGUILayout.LabelField("Phím tắt: Ctrl+S lưu · Ctrl+Z hoàn tác · Delete xoá ô đang chọn (tab Đội hình).",
                                       EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Nút \"Soát lỗi\" ở góc trên phải rà toàn bộ thư mục dữ liệu; bấm một dòng "
                                     + "trong khay kết quả là nhảy thẳng tới chỗ sai.", EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Hướng dẫn đầy đủ cho người không biết lập trình: docs/formations-guide.md",
                                       EditorStyles.miniLabel);
        }

        void VeOTrangChao(int i)
        {
            var o = GUILayoutUtility.GetRect(0f, 74f, GUILayout.ExpandWidth(true));
            o = new Rect(o.x + 6f, o.y + 3f, o.width - 12f, o.height - 6f);

            bool trong_o = o.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(o, trong_o ? new Color(0.30f, 0.34f, 0.40f) : new Color(0.24f, 0.25f, 0.27f));
                EditorGUI.LabelField(new Rect(o.x + 14f, o.y + 10f, o.width - 28f, 22f),
                                     (i + 1) + ". " + _tabs[i].Title, OTieuDeStyle);
                EditorGUI.LabelField(new Rect(o.x + 14f, o.y + 34f, o.width - 28f, 34f),
                                     _tabs[i].MoTa, OMoTaStyle);

                // Chấm "chưa lưu" NGAY TRÊN Ô: trang chào là chỗ duy nhất thấy được cả bốn tab một
                // lượt, nên nó phải trả lời được câu "tôi còn bỏ dở việc ở đâu".
                if (_tabs[i].Dirty)
                {
                    var cu = GUI.color;
                    GUI.color = new Color(1f, 0.72f, 0.2f);
                    EditorGUI.LabelField(new Rect(o.xMax - 110f, o.y + 10f, 100f, 20f), "● chưa lưu",
                                         EditorStyles.boldLabel);
                    GUI.color = cu;
                }
            }
            EditorGUIUtility.AddCursorRect(o, MouseCursor.Link);
            if (Event.current.type == EventType.MouseDown && trong_o)
            {
                XinDoiTab(i);
                Event.current.Use();
            }
        }

        // ── Thanh trên ───────────────────────────────────────────────────────────

        void VeThanhTren()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            if (GUILayout.Toggle(_tab == TrangChao, new GUIContent("Trang chào",
                    "Màn hình giới thiệu bốn tab — chỗ bắt đầu cho người mới nhận bàn giao."),
                    EditorStyles.toolbarButton, GUILayout.Width(90f)))
                XinDoiTab(TrangChao);

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool chon = GUILayout.Toggle(_tab == i, new GUIContent(_tabs[i].Title, _tabs[i].MoTa),
                                             EditorStyles.toolbarButton, GUILayout.Width(160f));
                if (chon) XinDoiTab(i);
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button(new GUIContent("Soát lỗi", "Rà TOÀN BỘ thư mục dữ liệu và kể ra mọi "
                    + "chỗ sai kèm gợi ý sửa. Bấm một dòng trong khay kết quả để nhảy tới chỗ ấy."),
                    EditorStyles.toolbarButton, GUILayout.Width(80f)))
                Soat();

            bool ban = CoTabBan();
            using (new EditorGUI.DisabledScope(!ban))
                if (GUILayout.Button(new GUIContent("Lưu", _tab == TrangChao
                        ? "Ctrl+S — ghi ra đĩa phần chưa lưu của MỌI tab."
                        : "Ctrl+S — ghi ra đĩa phần chưa lưu của tab đang mở."),
                        EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    Luu();

            // Chỉ báo chỉ chiếm chỗ khi thật sự có gì chưa lưu — một chấm đứng đó mãi mãi thì mắt
            // người dùng lọc nó đi mất, và lúc cần nó nói thì không ai nhìn nữa.
            if (ban)
            {
                var cu = GUI.color;
                GUI.color = new Color(1f, 0.72f, 0.2f);
                GUILayout.Label("● chưa lưu", EditorStyles.toolbarButton, GUILayout.Width(90f));
                GUI.color = cu;
            }

            EditorGUILayout.EndHorizontal();
        }

        void VeDongDuLieu()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            if (string.IsNullOrEmpty(_dataDir))
                EditorGUILayout.LabelField(
                    "Chưa dò ra thư mục dữ liệu — bấm \"Chọn thư mục…\" để trỏ tay tới nơi chứa các file .json.",
                    LoiStyle);
            else
                EditorGUILayout.LabelField(
                    "Dữ liệu: " + _dataDir + (DangTroChoKhac() ? "   (khác mặc định)" : ""),
                    EditorStyles.miniLabel);

            if (GUILayout.Button(new GUIContent("Chọn thư mục…",
                    "Trỏ công cụ sang một thư mục dữ liệu khác — thư mục xuất cho server khác, bản "
                    + "sao lưu, hay bộ dữ liệu thử nghiệm. Nhớ trên MÁY BẠN, không lên git."),
                    EditorStyles.miniButton, GUILayout.Width(100f)))
                ChonThuMuc();

            // Chỉ hiện khi có nghĩa: nút "Về mặc định" lúc đang Ở mặc định là một nút không làm gì,
            // và nút không làm gì dạy người dùng rằng bấm nút ở đây có thể vô ích.
            using (new EditorGUI.DisabledScope(!DangTroChoKhac()))
                if (GUILayout.Button(new GUIContent("Về mặc định",
                        "Quay lại thư mục công cụ tự dò ra: " +
                        (string.IsNullOrEmpty(_thuMucMacDinh) ? "(chưa dò ra)" : _thuMucMacDinh)),
                        EditorStyles.miniButton, GUILayout.Width(90f)))
                    DoiThuMuc(_thuMucMacDinh);
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_canhBaoThuMuc))
                EditorGUILayout.HelpBox(_canhBaoThuMuc, MessageType.Warning);

            if (!string.IsNullOrEmpty(_loiLuu))
                EditorGUILayout.HelpBox(_loiLuu, MessageType.Error);
        }

        /// <summary>Mở hộp thoại chọn thư mục của hệ điều hành.
        /// <para>Bấm Huỷ trả về chuỗi rỗng — phải kiểm, nếu không thì huỷ lại thành "đổi sang thư
        /// mục rỗng" và người dùng mất chỗ đang đứng vì một cú bấm nhầm.</para></summary>
        void ChonThuMuc()
        {
            string batDau = !string.IsNullOrEmpty(_dataDir) ? _dataDir
                          : !string.IsNullOrEmpty(_thuMucMacDinh) ? _thuMucMacDinh
                          : Application.dataPath;

            string chon = EditorUtility.OpenFolderPanel("Chọn thư mục dữ liệu config", batDau, "");
            if (string.IsNullOrEmpty(chon)) return;          // người dùng bấm Huỷ

            // Nhớ TRƯỚC khi đổi, dán SAU khi đổi: DoiThuMuc xoá câu cảnh báo cũ (đúng như nó nên
            // làm), nên đặt câu mới trước lời gọi là tự tay nuốt nó đi.
            bool trong = !ThuMucDuLieu.CoFileConfig(chon);
            if (!DoiThuMuc(chon)) return;

            // Thư mục không có file quen mặt vẫn cho dùng — có thể họ cố ý dựng bộ mới từ đầu. Nhưng
            // nói ra, vì đây cũng đúng là dấu hiệu của việc chọn nhầm một cấp thư mục.
            if (trong)
                _canhBaoThuMuc = "Thư mục vừa chọn chưa có file config nào (formations.json, roster.json, "
                               + "stages.json, scenario.json). Nếu bạn đang dựng bộ dữ liệu mới thì đúng "
                               + "rồi; còn không thì kiểm lại xem có chọn nhầm thư mục cha không.";
        }

        // ── Khay soát lỗi ────────────────────────────────────────────────────────

        /// <summary>Khay ẨN khi không có gì để nói — chỗ trống trên màn hình quý hơn một dòng
        /// "không có lỗi" đứng đó cả ngày.</summary>
        void VeKhayLoi()
        {
            if (_issues.Count == 0)
            {
                if (_daSoat)
                {
                    EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
                    GUILayout.Label("Soát xong: dữ liệu sạch.", EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Ẩn", EditorStyles.toolbarButton, GUILayout.Width(50f)))
                        _daSoat = false;
                    EditorGUILayout.EndHorizontal();
                }
                return;
            }

            int loi = 0;
            foreach (var i in _issues) if (i.Level == IssueLevel.Error) loi++;

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label($"Soát lỗi: {loi} lỗi · {_issues.Count - loi} cảnh báo — bấm một dòng để nhảy tới chỗ sai.",
                            EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Đóng khay", EditorStyles.toolbarButton, GUILayout.Width(80f)))
            {
                _issues.Clear();
                _daSoat = false;
            }
            EditorGUILayout.EndHorizontal();

            _cuonKhay = EditorGUILayout.BeginScrollView(_cuonKhay, GUILayout.Height(170f));
            foreach (var issue in _issues) VeMotDong(issue);
            EditorGUILayout.EndScrollView();
        }

        void VeMotDong(ConfigIssue issue)
        {
            EditorGUILayout.BeginHorizontal();

            var cu = GUI.color;
            GUI.color = issue.Level == IssueLevel.Error ? new Color(1f, 0.45f, 0.4f)
                                                        : new Color(1f, 0.8f, 0.3f);
            GUILayout.Label(issue.Level == IssueLevel.Error ? "LỖI" : "cảnh báo",
                            EditorStyles.miniLabel, GUILayout.Width(60f));
            GUI.color = cu;

            string nhan = string.IsNullOrEmpty(issue.Path) ? issue.File : issue.File + " : " + issue.Path;
            string chu = string.IsNullOrEmpty(issue.Suggestion)
                       ? $"{nhan} — {issue.Message}"
                       : $"{nhan} — {issue.Message}  ({issue.Suggestion})";

            // Cả dòng là một cái nút: bấm đâu cũng nhảy được, không phải nhắm vào một chữ nhỏ xíu.
            if (GUILayout.Button(new GUIContent(chu, chu), DongLoiStyle))
                NhayToi(issue);

            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Chuyển sang tab CHỦ QUẢN của chỗ sai rồi giao mảnh giấy cho tab. Cửa sổ không
        /// biết bên trong tab có gì, nên nó chỉ mở đúng ngăn kéo.
        /// <para>Việc chọn ngăn kéo nào nằm ở <see cref="KhayLoiDinhTuyen"/> — lớp thuần C# có test —
        /// chứ không ở đây: luật "lỗi mã hình thì về tab FX dù nó nằm trong roster.json" là thứ dễ
        /// làm sai nhất trong cả việc định tuyến.</para>
        /// <para>Đang ở trang chào mà không đoán ra tab thì mở tab đầu tiên, chứ đừng để người dùng
        /// bấm một dòng lỗi rồi vẫn ngồi nhìn trang chào không hiểu vừa xảy ra chuyện gì.</para></summary>
        void NhayToi(ConfigIssue issue)
        {
            int dich = (int)KhayLoiDinhTuyen.Tab(issue);
            if (dich < 0 || dich >= _tabs.Length) dich = _tab == TrangChao ? 0 : _tab;
            XinDoiTab(dich);
            _tabs[dich].Reveal(issue);
            Repaint();
        }

        // ── Hành động ────────────────────────────────────────────────────────────

        /// <summary>Chạy bộ soát lỗi trên TOÀN BỘ thư mục dữ liệu.
        /// <para>Cửa sổ KHÔNG tự viết luật nào: nó gom file bằng <see cref="ConfigDocStore"/> rồi
        /// đưa hết cho <see cref="ConfigValidator"/>. File không parse nổi được ghép vào đầu danh
        /// sách vì nó chặn mọi thứ phía sau — soát tiếp mà không nói ra là báo "sạch" cho một thư
        /// mục game còn chẳng nạp được.</para></summary>
        public void Soat()
        {
            _issues.Clear();
            _daSoat = true;

            List<ConfigIssue> hong;
            var input = ConfigDocStore.LoadForValidation(_dataDir, KhoNgoaiHinh(), out hong);
            _issues.AddRange(hong);
            _issues.AddRange(ConfigValidator.Validate(input));
            Repaint();
        }

        /// <summary>Nút Lưu / Ctrl+S. Ở một tab thì ghi phần của tab ấy; ở TRANG CHÀO thì ghi mọi tab
        /// còn dở, vì lúc đó không có "tab đang mở" nào để mà ghi — và trang chào chính là chỗ liệt
        /// kê ra tab nào đang dở.</summary>
        void Luu()
        {
            _loiLuu = "";

            if (_tab == TrangChao)
            {
                // Soi TRƯỚC khi ghi cái đầu tiên: hai tab cùng sửa dở một file thì không có thứ tự
                // nào cứu được, mà ghi được một nửa rồi mới kêu là để người dùng ở trạng thái nửa vời.
                var dangDo = new List<LuuTatCa.TabDangDo>();
                foreach (var t in _tabs)
                    if (t.Dirty) dangDo.Add(new LuuTatCa.TabDangDo(t.Title, t.FileSeGhi));
                string vaCham = LuuTatCa.VaCham(dangDo);
                if (vaCham != null)
                {
                    _loiLuu = vaCham;
                    ShowNotification(new GUIContent("Chưa lưu — hai tab đụng nhau"));
                    return;
                }

                var hong = new List<string>();
                int xong = 0;
                foreach (var t in _tabs)
                {
                    if (!t.Dirty) continue;
                    string e;
                    if (t.Save(out e)) xong++;
                    else hong.Add(t.Title + ": " + (string.IsNullOrEmpty(e) ? "không rõ vì sao." : e));
                }
                if (hong.Count > 0) _loiLuu = string.Join("\n", hong);
                ShowNotification(new GUIContent(xong == 0 ? "Không có gì để lưu" : "Đã lưu " + xong + " tab"));
                Soat();
                return;
            }

            string loi;
            if (!_tabs[_tab].Save(out loi))
            {
                _loiLuu = string.IsNullOrEmpty(loi) ? "lưu không xong (không rõ vì sao)." : loi;
                return;
            }
            ShowNotification(new GUIContent("Đã lưu"));
            // Soát lại ngay sau khi ghi: đây đúng là lúc người dùng muốn biết mình vừa làm hỏng gì.
            Soat();
        }

        bool CoTabBan()
        {
            foreach (var t in _tabs) if (t.Dirty) return true;
            return false;
        }

        // ── Dò đường ─────────────────────────────────────────────────────────────

        /// <summary>Đi ngược lên từ <c>Application.dataPath</c> tìm <c>Server/data</c>. Cùng cách và
        /// cùng độ sâu với <c>ScenarioLoader.ResolveDataDir</c> của server, để công cụ và server
        /// không bao giờ nhìn vào hai thư mục khác nhau. "" = không thấy.</summary>
        public static string DoThuMucDuLieu()
        {
            var d = new DirectoryInfo(Application.dataPath);
            for (int i = 0; i < 8 && d != null; i++, d = d.Parent)
            {
                string ung_vien = Path.Combine(d.FullName, "Server", "data");
                if (Directory.Exists(ung_vien)) return ung_vien;
            }
            return "";
        }

        /// <summary>Khoá cất lựa chọn thư mục. Gắn theo dự án nên hai dự án mở trên cùng một máy
        /// không giẫm lên nhau.</summary>
        static string KhoaThuMuc() => ThuMucDuLieu.KhoaNho(Application.dataPath);

        /// <summary>
        /// Thư mục dùng lúc mở cửa sổ: lựa chọn đã nhớ nếu còn dùng được, không thì về mặc định.
        ///
        /// <para><c>EditorPrefs</c> chứ không phải <c>SessionState</c>: đây là thứ phải sống qua cả
        /// lần tắt Unity — chọn lại thư mục mỗi sáng là thứ người ta bỏ dùng sau ba ngày. Và nó nằm
        /// trong sổ tay của Unity trên MÁY người dùng, không lên git, đúng như đã chốt.</para>
        /// </summary>
        string ThuMucLucMo()
        {
            _canhBaoThuMuc = "";
            string daNho = EditorPrefs.GetString(KhoaThuMuc(), "");
            if (string.IsNullOrEmpty(daNho)) return _thuMucMacDinh;

            string vuong = ThuMucDuLieu.LyDoKhongDungDuoc(daNho);
            if (vuong == null) return ThuMucDuLieu.ChuanHoa(daNho);

            // Nói ra và QUÊN lựa chọn hỏng đi, để lần mở sau không kêu lại cùng một câu.
            _canhBaoThuMuc = $"Thư mục bạn đã chọn không dùng được nữa ({vuong}) — đã quay về mặc định.";
            EditorPrefs.DeleteKey(KhoaThuMuc());
            return _thuMucMacDinh;
        }

        /// <summary>Đang trỏ vào chỗ KHÁC thư mục dò tự động hay không — dùng để dán nhãn cho đúng.
        /// So bằng <see cref="ThuMucDuLieu.CungMotCho"/> chứ không so chuỗi: hộp thoại của Unity trả
        /// gạch xuôi còn <c>Path.Combine</c> dựng gạch ngược, so thẳng là dán nhãn oan vĩnh viễn.</summary>
        bool DangTroChoKhac()
            => !string.IsNullOrEmpty(_dataDir) && !ThuMucDuLieu.CungMotCho(_dataDir, _thuMucMacDinh);

        /// <summary>
        /// Đổi thư mục dữ liệu. Hỏi trước nếu còn việc chưa lưu — đổi thư mục là mọi tab nạp lại từ
        /// chỗ mới, và phần đang sửa dở bay theo.
        /// </summary>
        /// <returns>true = đã đổi thật. false = vướng lỗi, trùng chỗ đang đứng, hoặc người dùng
        /// đổi ý ở hộp thoại — nơi gọi cần biết để đừng dán một câu cảnh báo về thư mục không hề
        /// được chọn.</returns>
        bool DoiThuMuc(string moi)
        {
            string vuong = ThuMucDuLieu.LyDoKhongDungDuoc(moi);
            if (vuong != null) { _loiLuu = "Không đổi được thư mục: " + vuong; return false; }

            string chuan = ThuMucDuLieu.ChuanHoa(moi);
            if (ThuMucDuLieu.CungMotCho(chuan, _dataDir)) return false;   // chọn lại đúng chỗ đang đứng

            if (CoTabBan() && !EditorUtility.DisplayDialog(
                    "Còn việc chưa lưu",
                    "Đổi sang thư mục khác là MỌI tab đọc lại từ chỗ mới, và phần bạn đang sửa dở "
                    + "sẽ mất.\n\nVẫn đổi?",
                    "Vứt và đổi", "Để tôi lưu đã"))
                return false;

            _dataDir = chuan;
            _canhBaoThuMuc = "";
            _loiLuu = "";
            // Nhớ lại NGUYÊN VĂN chỗ mặc định thì xoá khoá đi: mặc định đổi theo chỗ đặt dự án, nên
            // ghim cứng nó vào sổ tay là tự chuốc một đường dẫn chết khi ai đó chép dự án đi chỗ khác.
            if (ThuMucDuLieu.CungMotCho(chuan, _thuMucMacDinh)) EditorPrefs.DeleteKey(KhoaThuMuc());
            else EditorPrefs.SetString(KhoaThuMuc(), chuan);

            // Không phải dựng lại _tabs: NapNeuCan của mỗi tab đã tự so _dir với DataDir và nạp lại
            // khi lệch. Dựng lại còn xoá mất trạng thái không liên quan tới file (ô đang chọn, cuộn).
            _issues.Clear();
            _daSoat = false;
            Repaint();
            return true;
        }

        /// <summary>Mã ngoại hình CÓ THẬT trong kho art. <b>null = BỎ QUA kiểm này</b> (đúng quy ước
        /// của <see cref="ValidationInput.KnownVisualIds"/>): kho art dời chỗ mà ta kêu mọi VisualId
        /// là hỏng thì đó là kêu oan toàn bộ, và người dùng sẽ tắt bộ soát lỗi đi.
        /// <para>Tab cũng gọi để dựng danh sách chọn cho ô <c>VisualId</c> — CÙNG một hàm, để cái
        /// bộ soát lỗi coi là hợp lệ đúng bằng cái ô nhập cho chọn.</para></summary>
        internal static HashSet<string> KhoNgoaiHinh()
        {
            string dir = Path.Combine(Application.dataPath, ThuMucNgoaiHinh);
            if (!Directory.Exists(dir)) return null;
            var ids = new HashSet<string>();
            foreach (string f in Directory.GetFiles(dir, "unit_*.asset"))
                ids.Add(Path.GetFileNameWithoutExtension(f).Substring("unit_".Length));
            return ids;
        }

        // ── Kiểu vẽ ──────────────────────────────────────────────────────────────

        static GUIStyle _dongLoi, _loi;

        /// <summary>Dòng lỗi: nút CĂN TRÁI, không viền — trông như một dòng chữ nhưng bấm được cả dòng.</summary>
        static GUIStyle DongLoiStyle
        {
            get
            {
                if (_dongLoi == null)
                    _dongLoi = new GUIStyle(EditorStyles.label)
                    {
                        alignment = TextAnchor.MiddleLeft,
                        richText = false,
                        wordWrap = false,
                    };
                return _dongLoi;
            }
        }

        static GUIStyle LoiStyle
        {
            get
            {
                if (_loi == null)
                {
                    _loi = new GUIStyle(EditorStyles.miniLabel);
                    _loi.normal.textColor = new Color(1f, 0.45f, 0.4f);
                }
                return _loi;
            }
        }

        // ── Kiểu vẽ của trang chào ───────────────────────────────────────────────

        static GUIStyle _tieuDe, _moTa, _oTieuDe, _oMoTa;

        static GUIStyle TieuDeStyle
        {
            get
            {
                if (_tieuDe == null)
                    _tieuDe = new GUIStyle(EditorStyles.boldLabel) { fontSize = 20 };
                return _tieuDe;
            }
        }

        static GUIStyle MoTaStyle
        {
            get
            {
                if (_moTa == null)
                    _moTa = new GUIStyle(EditorStyles.label) { wordWrap = true };
                return _moTa;
            }
        }

        static GUIStyle OTieuDeStyle
        {
            get
            {
                if (_oTieuDe == null)
                {
                    _oTieuDe = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 };
                    _oTieuDe.normal.textColor = new Color(0.93f, 0.94f, 0.96f);
                }
                return _oTieuDe;
            }
        }

        static GUIStyle OMoTaStyle
        {
            get
            {
                if (_oMoTa == null)
                {
                    _oMoTa = new GUIStyle(EditorStyles.label) { wordWrap = true };
                    _oMoTa.normal.textColor = new Color(0.76f, 0.78f, 0.82f);
                }
                return _oMoTa;
            }
        }
    }
}

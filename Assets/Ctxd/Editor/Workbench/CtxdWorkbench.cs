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

        /// <summary>Có sửa đổi chưa ghi ra đĩa hay không — cửa sổ dùng để bật chỉ báo "● chưa lưu".</summary>
        bool Dirty { get; }

        void Draw(CtxdWorkbench w);

        /// <summary>Ghi phần dữ liệu của tab. false + <paramref name="error"/> nói rõ vì sao;
        /// "lưu thất bại" trong im lặng đúng là căn bệnh mà cả công cụ này sinh ra để chữa.</summary>
        bool Save(out string error);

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
        /// Đường dẫn ghi trong bảng mô tả của trường VisualId — art dời chỗ thì sửa cả hai nơi.</summary>
        const string VisualDir = "Ctxd/Sample/Visuals";

        IWorkbenchTab[] _tabs;
        int _tab;

        string _dataDir = "";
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
            _dataDir = DoThuMucDuLieu();
            if (_tabs == null) _tabs = TaoCacTab();

            // Nhận lại việc đang làm dở của TRƯỚC lần nạp miền ứng dụng. Trường thường của C# không
            // sống qua đó được — cả mảng _tabs cũng vừa bị vứt đi và dựng lại ngay ở trên.
            _tab = SessionState.GetInt(KhoaTab, 0);
            if (_tab < 0 || _tab >= _tabs.Length) _tab = 0;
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

        /// <summary>Bốn tab của bản thiết kế. Hai tab sau chưa có nội dung — chỗ trống có tên còn hơn
        /// một cửa sổ trống không cho biết sẽ có gì.</summary>
        static IWorkbenchTab[] TaoCacTab()
            => new IWorkbenchTab[]
            {
                new TabFormation(),
                new TabGeneral(),
                new TabChuaLam("Màn chơi & Địa hình", "thẻ màn stages.json và các file kịch bản trận"),
                new TabChuaLam("FX & Ngoại hình", "tra mã hình lính và hiệu ứng"),
            };

        void OnGUI()
        {
            if (_tabs == null) _tabs = TaoCacTab();

            // Bật cơ chế sẵn có của Unity: có cờ này thì đóng cửa sổ sẽ HỎI chứ không lặng lẽ vứt.
            // Đặt mỗi frame vì nó rẻ và vì không có một chỗ nào khác biết chắc khi nào cờ bẩn đổi.
            hasUnsavedChanges = CoTabBan();

            VeThanhTren();
            VeDongDuLieu();

            _cuonThan = EditorGUILayout.BeginScrollView(_cuonThan, GUILayout.ExpandHeight(true));
            _tabs[_tab].Draw(this);
            EditorGUILayout.EndScrollView();

            VeKhayLoi();
        }

        // ── Thanh trên ───────────────────────────────────────────────────────────

        void VeThanhTren()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool chon = GUILayout.Toggle(_tab == i, _tabs[i].Title, EditorStyles.toolbarButton,
                                             GUILayout.Width(170f));
                if (chon) _tab = i;
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Soát lỗi", EditorStyles.toolbarButton, GUILayout.Width(80f)))
                Soat();

            bool ban = CoTabBan();
            using (new EditorGUI.DisabledScope(!ban))
                if (GUILayout.Button("Lưu", EditorStyles.toolbarButton, GUILayout.Width(60f)))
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
                    "Chưa dò ra thư mục dữ liệu — cần một thư mục Server/data ở cùng cây thư mục với Assets.",
                    LoiStyle);
            else
                EditorGUILayout.LabelField("Dữ liệu: " + _dataDir, EditorStyles.miniLabel);

            if (GUILayout.Button("Dò lại", EditorStyles.miniButton, GUILayout.Width(60f)))
                _dataDir = DoThuMucDuLieu();
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_loiLuu))
                EditorGUILayout.HelpBox(_loiLuu, MessageType.Error);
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

        /// <summary>Chuyển sang tab CHỦ QUẢN của file rồi giao chỗ sai cho tab. Cửa sổ không biết
        /// bên trong tab có gì, nên nó chỉ mở đúng ngăn kéo và đưa mảnh giấy vào.</summary>
        void NhayToi(ConfigIssue issue)
        {
            int dich = TabChuaFile(issue.File);
            if (dich >= 0) _tab = dich;
            _tabs[_tab].Reveal(issue);
            Repaint();
        }

        /// <summary>-1 = không tab nào nhận file này (thư mục hỏng, file lạ) → đứng yên tại tab hiện tại.</summary>
        static int TabChuaFile(string file)
        {
            if (string.IsNullOrEmpty(file)) return -1;
            if (Trung(file, Ctxd.Server.FormationLoader.FileName)) return 0;
            if (Trung(file, "roster.json")) return 1;
            // stages.json và MỌI file kịch bản còn lại đều thuộc màn chơi.
            if (Trung(file, "stages.json") || file.EndsWith(".json", System.StringComparison.OrdinalIgnoreCase))
                return 2;
            return -1;
        }

        static bool Trung(string a, string b) => string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);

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

        void Luu()
        {
            _loiLuu = "";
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

        /// <summary>Mã ngoại hình CÓ THẬT trong kho art. <b>null = BỎ QUA kiểm này</b> (đúng quy ước
        /// của <see cref="ValidationInput.KnownVisualIds"/>): kho art dời chỗ mà ta kêu mọi VisualId
        /// là hỏng thì đó là kêu oan toàn bộ, và người dùng sẽ tắt bộ soát lỗi đi.
        /// <para>Tab cũng gọi để dựng danh sách chọn cho ô <c>VisualId</c> — CÙNG một hàm, để cái
        /// bộ soát lỗi coi là hợp lệ đúng bằng cái ô nhập cho chọn.</para></summary>
        internal static HashSet<string> KhoNgoaiHinh()
        {
            string dir = Path.Combine(Application.dataPath, VisualDir);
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
    }

    /// <summary>
    /// Tab chưa có nội dung. Nó tồn tại để khung cửa sổ chạy được ĐẦY ĐỦ ngay từ bây giờ — bấm
    /// chuyển tab, bấm Soát lỗi, bấm vào một dòng lỗi và thấy nó nhảy đúng ngăn — trước khi bất kỳ
    /// tab thật nào ra đời. Tab thật thay thế bằng cách hiện thực <see cref="IWorkbenchTab"/>.
    /// </summary>
    sealed class TabChuaLam : IWorkbenchTab
    {
        readonly string _title, _seLam;
        ConfigIssue _dangCho;

        public TabChuaLam(string title, string seLam)
        {
            _title = title;
            _seLam = seLam;
        }

        public string Title => _title;

        /// <summary>Chưa sửa được gì thì không bao giờ bẩn — và cũng không bao giờ được báo "đã lưu"
        /// cho một thứ chưa hề ghi ra đĩa.</summary>
        public bool Dirty => false;

        public void Draw(CtxdWorkbench w)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(_title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Tab này chưa làm — sẽ là: " + _seLam + ".", EditorStyles.wordWrappedLabel);

            if (_dangCho != null)
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(
                    $"Khay soát lỗi vừa chỉ tới đây:\n{_dangCho.File} : {_dangCho.Path}\n{_dangCho.Message}",
                    MessageType.Info);
            }
        }

        public bool Save(out string error)
        {
            error = "tab này chưa sửa được gì nên cũng chưa có gì để lưu.";
            return false;
        }

        public void Reveal(ConfigIssue issue) => _dangCho = issue;

        /// <summary>Chưa sửa được gì thì cũng chẳng có gì để giữ qua lần biên dịch lại.</summary>
        public string LuuPhien() => null;

        public void KhoiPhucPhien(string phien) { }
    }
}

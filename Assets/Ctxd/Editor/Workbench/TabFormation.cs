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

        int _iDoiHinh = -1;
        FormationEditModel _mh;

        Vector2 _cuonDS, _cuonPhai;
        float _pxDonVi = 62f;
        int _hangMoi;

        bool _dangKeo;
        Vector2 _lechKeo;
        int _idKeo;

        /// <summary>Yêu cầu mở đội hình khác, XỬ LÝ Ở CUỐI <see cref="Draw"/>: hộp thoại hỏi "còn
        /// thay đổi chưa lưu" mà bật lên giữa chừng thì các nhóm layout của IMGUI đang mở dở.</summary>
        int _xinMo = -1;

        ConfigIssue _choXem;

        /// <summary>Chuỗi phiên nhận từ cửa sổ lúc <c>OnEnable</c>, chờ áp khi đã nạp xong thư viện.</summary>
        string _phienCho;

        /// <summary>Lời báo "vừa qua một lần biên dịch lại" — hiện cho tới khi người dùng tự tắt.
        /// Khôi phục trong IM LẶNG cũng nguy hiểm gần bằng mất trong im lặng: người dùng phải biết
        /// mình đang cầm một bản CHƯA LƯU và ngăn xếp hoàn tác đã bị cắt.</summary>
        string _canhBaoPhien;

        // ── Giao kèo với cửa sổ ──────────────────────────────────────────────────

        public string Title => "Đội hình";

        public bool Dirty => _mh != null && _mh.Dirty;

        public bool Save(out string error)
        {
            if (_lib == null || _mh == null || _iDoiHinh < 0 || _iDoiHinh >= _lib.Formations.Count)
            {
                error = "chưa mở đội hình nào nên không có gì để lưu.";
                return false;
            }
            // Dựng bản mới BÊN CẠNH rồi mới thay: ghi hỏng thì thư viện trong RAM còn nguyên như cũ,
            // người dùng bấm Lưu lại được mà không phải nạp lại từ đầu.
            var tam = new FormationLibraryDto();
            tam.Formations.AddRange(_lib.Formations);
            tam.Formations[_iDoiHinh] = _mh.ToDto();

            if (!ConfigDocStore.WriteFormations(_dir, tam, out error)) return false;

            _lib = tam;
            _mh.MarkSaved();       // KHÔNG nạp lại: nạp lại là quét sạch ngăn xếp hoàn tác
            _loiLuu = "";
            return true;
        }

        /// <summary>Khay soát lỗi trỏ tới một chỗ trong formations.json: mở đúng đội hình và chọn
        /// đúng ô. Đường dẫn có dạng <c>Formations[2](muiten).Cells[3].Troop</c>.
        /// <para>Đang có thay đổi chưa lưu thì KHÔNG tự nhảy sang đội hình khác — nhảy là mất sạch
        /// công người ta vừa xếp. Chỉ ghi lại lời nhắn, người dùng tự bấm sang.</para></summary>
        public void Reveal(ConfigIssue issue)
        {
            _choXem = issue;
            if (issue == null || _lib == null) return;

            int f = ChiSoTrong(issue.Path, "Formations[");
            if (f >= 0 && f < _lib.Formations.Count && f != _iDoiHinh)
            {
                if (Dirty) return;                 // giữ nguyên, lời nhắn đã hiện ở cột trái
                MoDoiHinh(f);
            }
            int o = ChiSoTrong(issue.Path, "Cells[");
            if (o >= 0 && _mh != null && o < _mh.Cells.Count) _mh.Selected = o;
        }

        // ── Sống qua lần Unity nạp lại miền ứng dụng ─────────────────────────────
        //
        //  Mỗi lần biên dịch lại script là mọi đối tượng C# trong Editor bị vứt đi và dựng lại.
        //  Không gói lại thì người dùng xếp quân hai mươi phút, sực nhớ sửa một dòng C#, quay lại
        //  thấy sân trống — và KHÔNG MỘT LỜI báo là vừa mất cái gì.

        public string LuuPhien() => FormationEditSession.Pack(_mh, _iDoiHinh);

        public void KhoiPhucPhien(string phien) => _phienCho = phien;

        /// <summary>Áp ảnh chụp phiên trước lên thư viện VỪA NẠP LẠI — gọi ngay sau khi đọc file, vì
        /// trước đó chưa có thư viện để mà tra đội hình nào.
        /// <para>Không tìm ra chỗ (đội hình bị xoá khỏi file từ bên ngoài) thì KÊU TO chứ không lặng
        /// lẽ dựng lại vào một chỗ bất kỳ — dựng nhầm chỗ rồi bấm Lưu là đè mất đội hình khác.</para></summary>
        void ApPhienDaCat()
        {
            var p = FormationEditSession.Unpack(_phienCho);
            _phienCho = null;
            if (p == null || _lib == null) return;

            int i = p.TimChoTrong(_lib.Formations);
            if (i < 0)
            {
                _canhBaoPhien = $"Unity vừa biên dịch lại script. Bản sửa dở của đội hình \"{p.Id}\" ĐÃ được "
                              + "giữ lại, nhưng trong formations.json không còn chỗ nào nhận nó (đội hình bị "
                              + "xoá hoặc đổi Id từ bên ngoài) nên KHÔNG khôi phục được. Kiểm lại file trước "
                              + "khi bấm Lưu.";
                return;
            }

            _iDoiHinh = i;
            _mh = p.DungLaiMoHinh();
            if (p.Dirty)
                _canhBaoPhien = "Unity vừa biên dịch lại script. Bản sửa DỞ đã được khôi phục và vẫn đang ở "
                              + "trạng thái CHƯA LƯU — nhưng LỊCH SỬ HOÀN TÁC thì không giữ qua được, nút "
                              + "Hoàn tác bắt đầu lại từ đây.";
        }

        // ── Vẽ ───────────────────────────────────────────────────────────────────

        public void Draw(CtxdWorkbench w)
        {
            NapNeuCan(w.DataDir);

            // Vẽ TRƯỚC MỌI THỨ, kể cả trước lời báo lỗi nạp: đây là câu duy nhất cho người dùng biết
            // họ vừa đi qua một lần biên dịch lại và đang cầm cái gì trong tay.
            if (!string.IsNullOrEmpty(_canhBaoPhien))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(_canhBaoPhien, MessageType.Warning);
                if (GUILayout.Button("Đã hiểu", GUILayout.Width(90f))) _canhBaoPhien = null;
            }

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
                string nhan = TenHienThi(f) + (dangMo && Dirty ? "  ●" : "");
                if (GUILayout.Toggle(dangMo, nhan, EditorStyles.miniButton) && !dangMo)
                    _xinMo = i;                    // đổi đội hình để CUỐI Draw mới làm
            }
            EditorGUILayout.EndScrollView();

            if (_choXem != null)
            {
                EditorGUILayout.HelpBox(
                    "Khay soát lỗi trỏ tới:\n" + _choXem.Path + "\n" + _choXem.Message
                    + (Dirty ? "\n\n(còn thay đổi chưa lưu nên chưa tự nhảy sang — lưu hoặc hoàn tác rồi bấm lại dòng lỗi)" : ""),
                    MessageType.Info);
            }

            if (_mh != null)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Đội hình đang mở", EditorStyles.boldLabel);
                var spec = ConfigSchema.Get("formation");

                EditorGUI.BeginChangeCheck();
                string id = EditorGUILayout.TextField(Nhan(spec, "Id"), _mh.Id ?? "");
                if (EditorGUI.EndChangeCheck()) _mh.SetId(id);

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
            else if (e.keyCode == KeyCode.Z && (e.control || e.command))
            {
                _mh.Undo();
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

        void NapNeuCan(string dir)
        {
            if (_daThuNap && string.Equals(_dir, dir, StringComparison.Ordinal)) return;
            _dir = dir;
            _daThuNap = true;                    // nạp hỏng thì ĐỪNG thử lại mỗi frame — đó là đọc đĩa 60 lần/giây
            _iDoiHinh = -1;
            _mh = null;
            _loiLuu = "";
            _lib = ConfigDocStore.ReadFormations(dir, out _loiNap);
            if (_lib != null && _lib.Formations.Count > 0) MoDoiHinh(0);
            ApPhienDaCat();          // đè lên đội hình mặc định ở trên nếu có việc đang làm dở
        }

        void MoDoiHinh(int i)
        {
            if (_lib == null || i < 0 || i >= _lib.Formations.Count) return;
            _iDoiHinh = i;
            _mh = FormationEditModel.Open(_lib.Formations[i]);
            _loiLuu = "";
        }

        /// <summary>Hỏi trước khi bỏ đội hình đang sửa dở. Chuyển tab mà mất im lặng công vừa xếp là
        /// đúng loại lỗi người dùng chỉ phát hiện ra sau khi đã quá muộn.</summary>
        bool DuocPhepRoiDoiHinh()
        {
            if (!Dirty) return true;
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

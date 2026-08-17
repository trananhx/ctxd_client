# Tra cứu trường config CTXD

> **Tài liệu này SINH TỰ ĐỘNG từ mã nguồn — ĐỪNG SỬA TAY, sửa sẽ mất khi sinh lại.**
> Muốn sửa mô tả một trường thì sửa ở `Assets/Ctxd/Config/Schema*.cs`, rồi chạy lại lệnh:
>
> ```
> dotnet run --project Server/CtxdServer.csproj -c Release -- gendocs
> ```

Tài liệu này là **bảng tra cứu từng trường** — đầy đủ nhưng khô. Muốn học cách xếp một
đội hình từ đầu, có ví dụ chạy được và danh sách bẫy, xem
**[hướng dẫn xếp đội hình](formations-guide.md)** trước — quay lại đây để tra một trường cụ thể.

> **Không muốn gõ JSON?** Mở dự án bằng Unity rồi vào menu **`CTXD` ▸ `Bàn Công Cụ`** —
> một cửa sổ 4 tab sửa được mọi thứ dưới đây bằng chuột, kèm nút soát lỗi bấm là nhảy
> tới đúng chỗ sai. Hướng dẫn cho người không biết lập trình:
> **[Mở bàn công cụ](formations-guide.md#mở-bàn-công-cụ--cách-dễ-nhất-không-phải-gõ-json)**.
> Ba lệnh dòng lệnh dùng được mà **không cần Unity**: `validate` (soát lỗi toàn bộ dữ liệu,
> thoát mã 1 nếu có lỗi) · `gendocs` (sinh lại chính file này) · `genformations` (sinh lại
> 4 đội hình dựng sẵn).

## Mục lục

- [Đội hình](#đội-hình) — `formations.json`
- [Ô đội hình](#ô-đội-hình) — `formations.json → Cells`
- [Tướng](#tướng) — `roster.json / stage_*.json`
- [Chiến pháp](#chiến-pháp) — `roster.json / stage_*.json → Skill1, Skill2`
- [Bước rule](#bước-rule) — `chiến pháp → Program`
- [Màn chơi](#màn-chơi) — `stages.json`
- [Kịch bản trận đánh](#kịch-bản-trận-đánh) — `scenario.json / <Id>.json`

## Đội hình

**File:** `formations.json`

| Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa |
|---|---|---|---|---|
| `Id` **(bắt buộc)** | chữ |  |  | Khoá duy nhất của đội hình. Tướng gọi đội hình này bằng ĐÚNG chuỗi đó ở trường FormationId. Gõ sai một chữ là tướng không tìm thấy đội hình và lặng lẽ rơi về cách xếp quân cũ. |
| `Name` | chữ | = Id |  | Tên hiển thị cho người đọc, vd "Cánh Cung". Bỏ trống thì lấy luôn Id làm tên. |
| `Desc` | chữ |  |  | Mô tả một dòng — ghi cho người sau hiểu ý đồ của đội hình này. Không ảnh hưởng gì tới trận đánh. |
| `NormalAtkMult` | số | 1.0 |  | Thưởng sát thương ĐÁNH THƯỜNG cho tướng dùng đội hình này. 1.0 = không thưởng, 1.2 = mạnh hơn 20%. Số ≤ 0 bị coi như KHÔNG KHAI (tự về 1.0) và server ghi cảnh báo — nếu không, gõ 0 với ý "không thưởng" sẽ xoá sạch sức đánh của tướng. |
| `NormalDefMult` | số | 1.0 |  | Thưởng phòng thủ trước đòn ĐÁNH THƯỜNG. Cũng như trên: số ≤ 0 coi như không khai. |
| `TacticAtkMult` | số | 1.0 |  | Thưởng sát thương CHIẾN PHÁP (đòn kỹ năng). Số ≤ 0 coi như không khai. |
| `TacticDefMult` | số | 1.0 |  | Thưởng phòng thủ trước CHIẾN PHÁP của địch. Số ≤ 0 coi như không khai. |
| `FavouredTroops` | danh sách | không khai | `KyBinh` · `ThuongBinh` · `CungBinh` · `ChienXa` · `MuuSi` | Danh sách binh chủng hợp với đội hình này, vd ["CungBinh"]. Hiện MỚI CHỈ là ghi chú gợi ý cho người config — CHƯA ảnh hưởng một con số nào trong trận. Tên gõ sai bị bỏ qua kèm cảnh báo. |
| `Cells` **(bắt buộc)** | lồng |  | xem bảng Ô đội hình | **Danh sách** các đối tượng. Danh sách ô — mỗi ô là một nhóm quân: vừa là một túi máu, vừa là một chỗ đứng trên sân. Để rỗng thì đội hình coi như vô hiệu: server cảnh báo rồi cho tướng dùng cách xếp quân cũ, tướng KHÔNG ăn được các hệ số thưởng ở trên. |

## Ô đội hình

**File:** `formations.json → Cells`

| Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa |
|---|---|---|---|---|
| `X` | số | 0 |  | Lệch NGANG so với trục giữa đội hình. Âm = dịch sang trái, dương = sang phải. Đơn vị là 1 khoảng cách nhóm, nên X = 1 nghĩa là đứng cạnh nhóm giữa đúng một chỗ. |
| `Y` | số | 0 |  | Lệch NÔNG/SÂU so với VẠCH CỦA HÀNG MÌNH — là ĐỘ LỆCH, không phải toạ độ tuyệt đối, nên hàng sau vẫn tự dồn lên khi hàng trước chết sạch. Số ÂM = nhô LÊN VỀ PHÍA ĐỊCH, dương = lùi ra sau. |
| `EX` | số | = X |  | Chỗ đứng NGANG riêng cho lúc GIÁP LÁ CÀ (khi hàng này đã lên tuyến đầu và đang đánh nhau). Bỏ trống = đứng nguyên chỗ cũ, không xê dịch khi vào trận. |
| `EY` | số | = Y |  | Chỗ đứng NÔNG/SÂU riêng cho lúc giáp lá cà. Đây chính là chỗ để tạo độ cong của thế cánh cung: hàng chờ thì dàn thẳng, xáp trận mới ưỡn giữa lên. Bỏ trống = đứng yên. |
| `Row` | số nguyên | 0 |  | Hàng LOGIC dùng cho LUẬT ĐÁNH NHAU: các ô cùng số Row họp thành một hàng, hàng có SỐ NHỎ NHẤT xáp trận và chịu đòn trước, chết sạch thì hàng có số nhỏ kế tiếp tiến lên. Số không cần liền mạch — khai Row 5 và Row 7 vẫn chạy, game chỉ xếp chúng theo thứ tự tăng dần. KHÔNG quyết định chỗ đứng — chỗ đứng là X/Y. Ba ô cùng Row nhưng Y khác nhau vẫn cùng đánh và cùng chết một lượt, dù trông chúng đứng so le trên sân. |
| `Neo` | đúng/sai | false |  | Bật (true) thì X/Y trở thành toạ độ TUYỆT ĐỐI: ô đứng chết một chỗ trên sân, không bị đẩy tới lui theo hàng, và luôn được vẽ ở tư thế đã áp sát. Dùng cho các cột quân neo bên hông. CHỈ ĐỔI CHỖ ĐỨNG, KHÔNG đổi thứ tự đánh: trong mô phỏng đánh nhau, ô Neo vẫn hoàn toàn theo Row như mọi ô khác — nó không được đánh trước, cũng không bị đánh trước. |
| `Troop` | chọn | theo binh chủng tướng | `KyBinh` · `ThuongBinh` · `CungBinh` · `ChienXa` · `MuuSi` | Binh chủng riêng của ô, cho phép trộn nhiều loại quân trong một đội hình. Bỏ trống = dùng binh chủng của tướng. LƯU Ý bộ binh viết là "ThuongBinh" — KHÔNG có "BoBinh"; gõ sai thì server cảnh báo rồi lặng lẽ dùng binh chủng của tướng, quân hiện ra sai loại mà không rõ vì sao. |
| `VisualId` | mã hình | theo binh chủng |  | Mã HÌNH LÍNH riêng cho ô, để trộn nhiều loại hình trong một đội hình. Bỏ trống = game tự chọn hình theo binh chủng. Danh sách mã có sẵn nằm ở Assets/Ctxd/Sample/Visuals/ — tên file unit_43.asset nghĩa là mã "43". Hiện có 8 mã: 2, 10, 31, 33, 43, 67, 102, 1001. |
| `Scale` | số | 0 → 1× |  | Phóng to/thu nhỏ hình lính của ô, NHÂN lên cỡ lính chung của sân. Để 0 nghĩa là cỡ thường (1×). Đặt 1.5 cho ô boss to hơn đám lính xung quanh. |
| `SpriteCols` | số nguyên | 0 → 3 |  | Số CỘT hình lính vẽ trong ô. Đây chỉ là cách VẼ, không phải quân số thật. Đặt 1 kèm SpriteRows = 1 để cả ô rút lại thành đúng MỘT hình (tướng đơn / boss). |
| `SpriteRows` | số nguyên | 0 → 2 |  | Số HÀNG hình lính vẽ trong ô. Đặt SpriteCols lớn cùng SpriteRows = 1 để dàn lính thành một dải mỏng. |
| `Weight` | số | 0 → 1 |  | Tỉ trọng chia quân số cho ô này. Để trống hết mọi ô = chia đều. Khai 2 cho ô đầu và 1 cho ô sau nghĩa là ô đầu nhận gấp đôi quân — nó dai gấp đôi vì quân số chính là máu. |

## Tướng

**File:** `roster.json / stage_*.json`

| Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa |
|---|---|---|---|---|
| `Id` **(bắt buộc)** | chữ |  |  | Khoá duy nhất của tướng, vd "guanyu". Màn chơi và đội hình người chơi chọn đều gọi tướng bằng đúng chuỗi này, nên đổi Id là đứt mọi chỗ đang trỏ tới. |
| `DisplayName` | chữ | = Id |  | Tên hiển thị trên màn hình, vd "Quan Vũ". Bỏ trống thì game hiện luôn Id ra cho người chơi thấy. |
| `Troop` | chọn | ThuongBinh | `KyBinh` · `ThuongBinh` · `CungBinh` · `ChienXa` · `MuuSi` | Binh chủng của tướng — quyết định hình lính, và quyết định tướng này bắt nạt được ai khi ĐÁNH THƯỜNG. Vòng khắc chế: bộ (ThuongBinh) khắc cung · cung (CungBinh) khắc kỵ · kỵ (KyBinh) khắc xe · xe (ChienXa) khắc bộ; riêng mưu sĩ (MuuSi) đứng NGOÀI vòng, không khắc ai và không bị ai khắc. Khắc chế chỉ cộng vào đòn ĐÁNH THƯỜNG, chiến pháp không được hưởng. Bộ binh viết là "ThuongBinh", KHÔNG có "BoBinh": gõ sai thì server nuốt im lặng và tướng tự thành ThuongBinh — trận vẫn chạy, chỉ là khắc chế tính theo binh chủng mà bạn không hề chọn. |
| `NormalAtk` | số | 500 |  | Sức đánh THƯỜNG — dùng cho đòn đánh mỗi hiệp, không phải chiến pháp. |
| `NormalDef` | số | 280 |  | Sức chống đỡ đòn đánh THƯỜNG của địch. |
| `TacticAtk` | số | 480 |  | Sức đánh của CHIẾN PHÁP (đòn kỹ năng). Tách riêng khỏi NormalAtk để làm được tướng đánh thường yếu nhưng chiến pháp mạnh, và ngược lại. |
| `TacticDef` | số | 260 |  | Sức chống đỡ CHIẾN PHÁP của địch. |
| `Strategy` | số | 75 |  | Mưu lược (计策) — KHÔNG quyết định chiến pháp có nổ hay không (cái đó do sĩ khí), cũng KHÔNG giúp né đòn. Nó làm đúng hai việc, cả hai đều là đấu trí tay đôi với tướng địch: (1) khi hai bên ra thế trận hoà nhau, bên mưu lược cao hơn được ĐÁNH TRƯỚC — bằng điểm thì phe công đi trước; (2) khi CẢ HAI cùng thả chiến pháp trong một hiệp, bên hơn mưu lược từ 30 điểm trở lên HOÁ GIẢI chiêu của đối phương (đối phương mất lượt nộ, chỉ còn đánh thường), hơn từ 60 điểm trở lên thì chiêu đó bị PHẢN NGƯỢC lên chính người vừa thi triển. Tướng đang dùng đòn thức tỉnh miễn nhiễm cả hai mức. |
| `Resilience` | số | 0.1 |  | Lì đòn (韧性) — KHÔNG dính gì tới tinh thần hay sĩ khí. Đây là một XÁC SUẤT ghi theo tỉ lệ 0–1: 0.1 nghĩa là 10% số lần bị trúng chiến pháp, sát thương nhận vào bị CHIA ĐÔI. Chỉ đỡ CHIẾN PHÁP, hoàn toàn không đỡ đòn đánh thường. Khai quá 1.0 cũng chỉ tính là 1.0 (tức lần nào cũng đỡ). VÀ NÓ KHÔNG ĐỠ ĐƯỢC ĐÒN THỨC TỈNH: chiến pháp thức tỉnh xuyên thẳng qua, bỏ qua cả phòng thủ lẫn lì đòn — đừng trông vào chỉ số này để chặn tướng thức tỉnh. Với chiến pháp thường thì đây là chỉ số thủ mạnh nhất game. |
| `TroopCapacity` | số nguyên | 3800 |  | TỔNG quân số của tướng. Đây chính là MÁU: quân chết hết là tướng thua. Con số này được chia cho các ô/nhóm trong đội hình, nên tăng nó là tăng độ dai của toàn bộ đội quân. |
| `Rows` | số nguyên | 4 |  | Số hàng quân. Các hàng xáp trận LẦN LƯỢT: hàng đầu đánh trước, chết sạch thì hàng sau tiến lên. LƯU Ý: nếu tướng có khai FormationId thì số hàng THẬT do đội hình trong thư viện quyết, trường này bị bỏ qua khi đánh — NHƯNG màn "Chọn tướng" vẫn đọc đúng trường này để khoe với người chơi, nên vẫn phải sửa cho khớp, không thì thẻ tướng nói dối. |
| `Level` | số nguyên | 100 |  | Cấp tướng. CHỈ để hiện lên thẻ tướng ở màn "Chọn tướng" — không cộng một điểm chỉ số nào. |
| `FiveStar` | đúng/sai | false |  | Đánh dấu tướng 5 sao. ĐÂY KHÔNG PHẢI NHÃN TRANG TRÍ — tướng 5 sao VÀO TRẬN VỚI THANH NỘ ĐẦY SẴN, tức có thể thả chiến pháp ngay hiệp 1 thay vì phải đánh vài hiệp gom nộ. Bật hay tắt cờ này làm lệch kết quả trận đấu, đừng bật chỉ vì muốn thẻ tướng trông oách. Ngoài ra nó cộng thẳng một cục lớn vào Lực chiến khoe trên thẻ. |
| `CanAwaken` | đúng/sai | false |  | Cho phép tướng THỨC TỈNH. Chỉ thật sự thức tỉnh khi chiến pháp Skill2 cũng được đánh dấu là chiến pháp thức tỉnh (IsAwakening) — bật mình trường này không đủ. |
| `StartAwakened` | đúng/sai | false |  | Cho tướng quyền dùng đòn thức tỉnh ngay từ đầu trận, khỏi cần Skill2 mang cờ IsAwakening. Đây chỉ là QUYỀN, không phải đòn tự nổ: muốn ra đòn thức tỉnh vẫn phải đủ nộ và vẫn phải bấm nút thi triển như thường. |
| `Skill1` | lồng | không có | xem bảng Chiến pháp | Chiến pháp phụ — CẢNH BÁO: tướng KHÔNG BAO GIỜ tự thi triển chiến pháp ở ô này. Điều kiện thả chiến pháp đòi có Skill2, nên tướng chỉ khai Skill1 thì cả trận chỉ biết đánh thường (roster mặc định đang mắc đúng lỗi này ở tướng "huangzhong"). Ô này chỉ dùng để: làm mắt xích cho chiến pháp khác nối chuỗi tới bằng NextTacticId, hiện tên dự phòng trên thẻ tướng khi không có Skill2, và cho nút thử tay khi soát lỗi. MUỐN TƯỚNG BIẾT DÙNG CHIÊU THÌ KHAI VÀO Skill2. |
| `Skill2` | lồng | không có | xem bảng Chiến pháp | Chiến pháp CHÍNH — và là ô DUY NHẤT tướng thật sự thi triển được. Bỏ trống thì tướng vĩnh viễn chỉ đánh thường, dù sĩ khí có đầy tới đâu và dù đã khai Skill1. Đây cũng là ô mang cờ thức tỉnh, và là tên chiến pháp khoe trên thẻ tướng. |
| `FormationId` | trỏ tới | không khai | Id của Đội hình | Trỏ tới một đội hình trong thư viện formations.json. ĐÂY LÀ CÁCH XẾP QUÂN ĐƯỢC KHUYẾN NGHỊ. Khai trường này thì thư viện THẮNG: nó quyết cả số hàng lẫn chỗ đứng, còn Formation / Rows / RowShape / RowShapes khai tay đều bị bỏ qua. Trỏ vào một Id không có trong thư viện, hoặc vào một đội hình rỗng ô, thì server cảnh báo rồi cho tướng rơi về đường cũ — và tướng KHÔNG ăn hệ số thưởng của đội hình. |
| `Formation` | danh sách | không khai | `KyBinh` · `ThuongBinh` · `CungBinh` · `ChienXa` · `MuuSi` | ĐƯỜNG CŨ — bảng binh chủng theo từng hàng, vd [["KyBinh","KyBinh"],["CungBinh"]] nghĩa là hàng đầu 2 nhóm kỵ binh, hàng sau 1 nhóm cung binh. Nay đã có thư viện đội hình (FormationId) thay thế; khai cả hai thì THƯ VIỆN THẮNG và bảng này bị bỏ qua hoàn toàn. Bỏ trống cả hai = quân dàn thành khối vuông đều theo Rows × GroupsPerRow. |
| `Deputy` | lồng | không có | xem bảng Tướng | Phó tướng đi kèm — khai y hệt một tướng đầy đủ. Nó CẮT một hàng của tướng chính ra làm quân của mình: chỉ số đánh/thủ/mưu lược và chiến pháp là của riêng nó, NHƯNG quân số thì KHÔNG — TroopCapacity khai cho phó tướng bị VỨT HOÀN TOÀN, quân của nó luôn đúng bằng một hàng của tướng chính. Ba trường hợp phó tướng bị bỏ: (1) tướng chính có khai FormationId — server giữ đội hình, bỏ phó tướng, có in cảnh báo; (2) tướng chính chỉ có 1 hàng — bỏ ÂM THẦM, không một dòng cảnh báo nào, đây là cái bẫy khó tìm nhất; (3) FormationId khai bên trong bản thân phó tướng thì vô nghĩa vì phó tướng luôn bị dựng lại thành 1 hàng đều. |
| `GroupsPerRow` | số nguyên | 0 → 3 |  | Số NHÓM quân mỗi hàng. Để 0 nghĩa là dùng mặc định 3. Đặt 1 cho tướng đơn độc (boss, đấu tay đôi). VÔ HIỆU khi tướng dùng FormationId: đội hình thư viện tự quyết mỗi hàng có bao nhiêu nhóm bằng chính số ô bạn khai trong hàng đó. |
| `SpriteCols` | số nguyên | 0 → 3 |  | Số CỘT hình lính vẽ trong mỗi nhóm. Chỉ là cách VẼ — một nhóm 6 hình vẫn có thể đại diện cho hàng nghìn quân. Đặt 1 kèm SpriteRows = 1 để mỗi nhóm chỉ còn đúng MỘT hình. |
| `SpriteRows` | số nguyên | 0 → 2 |  | Số HÀNG hình lính vẽ trong mỗi nhóm. Mặc định 3 cột × 2 hàng = 6 hình một nhóm. |
| `UnitScale` | số | 0 → 1× |  | Phóng to hình lính của tướng này, NHÂN lên cỡ lính chung của sân. Để 0 = cỡ lính thường. |
| `VisualId` | mã hình | theo binh chủng |  | Mã HÌNH LÍNH cho tướng này, vd "102". Bỏ trống = game tự chọn hình theo binh chủng. Danh sách mã có sẵn nằm ở Assets/Ctxd/Sample/Visuals/ — tên file unit_102.asset nghĩa là mã "102". Hiện có 8 mã: 2, 10, 31, 33, 43, 67, 102, 1001. |
| `EngageRows` | số nguyên | 0 → 1 |  | Số hàng ĐẦU được diễn hoạt cảnh đánh. Để 0 = chỉ hàng đầu vung tay. Đặt 2 cho cung binh để hàng thứ hai cũng bắn theo. Đây là hiệu ứng NHÌN, không thay đổi sát thương. |
| `RowShape` | chọn | HangNgang | `HangNgang` · `CanhCung` · `CanhTrai` · `CanhPhai` | ĐƯỜNG CŨ — dáng của hàng đang giao tranh: "HangNgang" dàn thẳng, "CanhCung" ưỡn giữa lên thành cung, "CanhTrai"/"CanhPhai" neo thành cột bên hông. Hàng phía sau luôn thẳng, tiến lên hàng đầu mới cong. Nay đã có thư viện đội hình (FormationId) thay thế và làm được nhiều hơn hẳn; khai cả hai thì THƯ VIỆN THẮNG. |
| `RowShapes` | danh sách | không khai | `HangNgang` · `CanhCung` · `CanhTrai` · `CanhPhai` | ĐƯỜNG CŨ — dáng RIÊNG cho từng hàng theo thứ tự, vd ["HangNgang","HangNgang","CanhTrai","CanhPhai"] cho hai hàng cuối tách ra làm cánh hai bên. Đè lên RowShape chung. Cũng đã có thư viện đội hình (FormationId) thay thế; khai cả hai thì THƯ VIỆN THẮNG. |
| `LowHpVisualId` | mã hình | không đổi hình |  | Mã hình "gãy giáp" — nhóm nào tụt xuống dưới ngưỡng LowHpPct thì đổi sang hình này ngay tại chỗ, cho người chơi thấy đội quân đang tơi tả. Bỏ trống = quân giữ nguyên hình cho tới lúc chết. Tra mã ở Assets/Ctxd/Sample/Visuals/ (xem thêm ở VisualId). |
| `LowHpPct` | số | 0 → 0.5 |  | Ngưỡng máu để đổi sang hình gãy giáp, ghi theo tỉ lệ 0–1. Để 0 nghĩa là dùng mặc định 0.5 (đổi hình khi còn dưới nửa quân). Không khai LowHpVisualId thì trường này vô nghĩa. |
| `LastRowMiddleSingle` | đúng/sai | false |  | Bật thì nhóm ở GIỮA HÀNG CUỐI gom lại thành một hình lớn duy nhất — cách thường dùng để cho thấy chủ tướng đứng sau lưng đội quân. Các nhóm khác không đổi, quân số cũng không đổi. VÔ HIỆU khi tướng dùng FormationId — đội hình thư viện không có khái niệm "nhóm giữa hàng cuối", bật lên sẽ KHÔNG THẤY GÌ XẢY RA. Muốn có hình lớn trong đội hình thư viện thì khai Scale / SpriteCols / SpriteRows ngay trên Ô mình chọn. |
| `LastRowMiddleVisualId` | mã hình | giữ art nhóm |  | Mã hình riêng cho cái hình lớn giữa hàng cuối (xem VisualId để biết tra mã ở đâu). Bỏ trống = phóng to hình sẵn có của nhóm đó. Cũng VÔ HIỆU khi dùng FormationId. |
| `LastRowMiddleScale` | số | 0 → 1.3 |  | Độ phóng to của hình giữa hàng cuối. Để 0 nghĩa là dùng mặc định 1.3 (to hơn lính thường 30%). Cũng VÔ HIỆU khi dùng FormationId. |
| `TerrainBonus` | bảng cặp | không khai | `Plain` · `Mountain` · `Forest` · `Water` · `City` · `Pass` | Thiên phú theo ĐỊA HÌNH: bảng cặp tên-địa-hình → tỉ lệ, vd {"City": 0.25, "Plain": 0.20}. Nó nhân thẳng vào SÁT THƯƠNG tướng gây ra (cả đánh thường lẫn chiến pháp) — 0.25 nghĩa là đánh mạnh thêm 25% khi trận diễn ra ở địa hình đó. Riêng "City" CHỈ áp cho phe CÔNG; tướng thủ khai City cũng không được gì. Tên địa hình gõ sai bị bỏ qua kèm cảnh báo. |
| `CounterVsTroop` | bảng cặp | không khai | `KyBinh` · `ThuongBinh` · `CungBinh` · `ChienXa` · `MuuSi` | Khắc chế RIÊNG của tướng này với từng binh chủng địch: bảng cặp tên-binh-chủng → tỉ lệ, vd {"CungBinh": 0.15} = đánh cung binh mạnh thêm 15%. Cộng CHỒNG lên vòng khắc chế chung (xem trường Troop), không thay thế nó. CHỈ áp cho đòn ĐÁNH THƯỜNG — chiến pháp không được hưởng một chút nào. Nhớ "ThuongBinh" chứ không phải "BoBinh": gõ sai thì cặp đó bị bỏ qua kèm cảnh báo, tướng mất trắng phần khắc chế mà bạn tưởng đã cho nó. |
| `Skill2Variants` | lồng | không khai | xem bảng Chiến pháp | **Danh sách** các đối tượng. Các BIẾN THỂ của chiến pháp chính theo địa hình. Mỗi biến thể là một chiến pháp đầy đủ, khai y như Skill2, có thêm hai trường của bảng Chiến pháp: TerrainTag (gắn với địa hình nào) và JiachengMult (đánh ở địa hình đó thì mạnh thêm bao nhiêu). LÚC RA ĐÒN, GAME TỰ CHỌN biến thể khớp địa hình trận đấu — người chơi không được chọn. Có một bảng mời chọn hiện lên nhưng hiện mới là bản nháp: nó chỉ chào tối đa 3 mục (chiến pháp gốc + 2 biến thể đầu tiên, khai nhiều hơn thì phần dư không được chào), và lựa chọn của người chơi chưa được dùng tới. Khai bao nhiêu biến thể cũng được, nhưng nếu hai biến thể cùng gắn một địa hình thì cái khai TRƯỚC thắng. Bỏ trống = chiến pháp chính dùng chung mọi địa hình. |

## Chiến pháp

**File:** `roster.json / stage_*.json → Skill1, Skill2`

| Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa |
|---|---|---|---|---|
| `Id` **(bắt buộc)** | chữ |  |  | Khoá duy nhất của chiến pháp, vd "wushen". Chiến pháp khác nối chuỗi tới nó bằng đúng chuỗi này ở trường NextTacticId. |
| `Name` | chữ | = Id |  | Tên hiển thị khi tướng thi triển, vd "Võ Thần Phụ Thể". Bỏ trống thì game hiện luôn Id. |
| `Kind` | chọn | Damage | `Damage` · `AoeDamage` · `Confusion` · `InstantTo1Hp` · `Pushback` · `Buff` · `Heal` · `Rule` · `Fire` | Kiểu hiệu ứng ĐÚC SẴN: "Damage" đánh một mục tiêu · "AoeDamage" đánh lan nhiều hàng · "Confusion" gây hỗn loạn · "InstantTo1Hp" vắt kiệt xuống sát mức chết · "Pushback" đẩy lùi · "Fire" hoả công cháy dai nhiều hiệp · "Rule" chương trình tự ghép. Hai kiểu cần nói rõ: "Heal" hồi quân cho CHÍNH TƯỚNG THI TRIỂN (không phải cho đồng minh, không phải cho mục tiêu), lượng hồi = sức đánh chiến pháp × Power; và "Buff" hiện làm Y HỆT "Heal", chỉ khác là có thêm vầng sáng dưới chân — nó KHÔNG tăng một chỉ số nào cả, đừng dùng nó với ý cộng sức đánh. LƯU Ý: nếu có khai Program thì trường này BỊ BỎ QUA HOÀN TOÀN — server tự đặt thành "Rule", nên đừng mất công chỉnh Kind rồi thắc mắc sao không thấy đổi gì. |
| `RowsHit` | số nguyên | 1 |  | Số hàng quân địch bị đòn quét qua. Nhưng nó còn NHÂN SÁT THƯƠNG lên: mỗi hàng thêm khoảng +35% (2 hàng = +35%, 3 hàng = +70%). CẨN THẬN VỚI CHIẾN PHÁP DÙNG Program: chương trình tự chọn hàng nên RowsHit không còn quyết định đánh trúng đâu — NHƯNG phần nhân sát thương thì VẪN ÁP. Một chiêu Program còn sót "RowsHit": 3 từ bản cũ sẽ âm thầm mạnh hơn 70% so với con số bạn đang cân, nên chuyển sang Program thì nhớ đưa RowsHit về 1. |
| `Power` | số | 1.0 |  | Hệ số mạnh yếu của chiến pháp, nhân vào sức đánh chiến pháp (TacticAtk) của tướng. 1.0 = đánh ngang sức chiến pháp gốc, 1.9 = mạnh gần gấp đôi. |
| `IsAwakening` | đúng/sai | false |  | Đánh dấu đây là chiến pháp THỨC TỈNH. Khi tướng đã thức tỉnh, đòn này bỏ qua phòng thủ, bỏ qua may rủi và KHÔNG THỂ BỊ NÉ. Đây cũng là cờ mà CanAwaken của tướng chờ đợi: tướng bật CanAwaken nhưng chiến pháp chính không bật cờ này thì không bao giờ thức tỉnh. |
| `FixedPower` | số | 0 → Power × 2 |  | Hệ số mạnh yếu dùng RIÊNG khi đã thức tỉnh, thay cho Power. Để 0 nghĩa là tự lấy Power nhân đôi. Không thức tỉnh thì trường này không có tác dụng gì. |
| `ConfusionTurns` | số nguyên | 1 |  | Số hiệp địch bị HỖN LOẠN. Hỗn loạn làm ĐÚNG MỘT VIỆC: khoá chiến pháp, địch không thi triển được trong ngần ấy hiệp. Nó KHÔNG làm quân đánh lung tung và KHÔNG làm mất lượt — địch vẫn đánh thường bình thường, vẫn nhắm đúng mục tiêu, chỉ là không ra chiêu được. Khai 1 = địch câm chiêu 1 hiệp. Chỉ dùng khi Kind = "Confusion". |
| `PushbackTroops` | số nguyên | 0 |  | Số quân bị thổi bay THÊM ngoài sát thương thường, khi Kind = "Pushback". Địch né được đòn thì không mất quân nào. Đây là con số quân TUYỆT ĐỐI, không phải phần trăm. |
| `NextTacticId` | trỏ tới | không nối | Id của Chiến pháp | Nối CHUỖI sang chiến pháp kế: thi triển xong đòn này thì nổ tiếp đòn kia trong cùng lượt. Mỗi mắt xích sau yếu dần đi. Game tự chặn vòng lặp nếu lỡ nối quay ngược lại. Chiến pháp được trỏ tới phải tồn tại trong trận, không thì chuỗi đứt ở đó. |
| `Undodgeable` | đúng/sai | false |  | Bật thì đòn này KHÔNG BAO GIỜ bị né (必中). Chiến pháp thức tỉnh vốn đã không né được, nên trường này dành cho chiến pháp thường muốn chắc ăn. |
| `GrantsLuanwu` | đúng/sai | false |  | Bật thì thi triển xong tướng nhận trạng thái LOẠN VŨ trong 2 hiệp. Loạn Vũ KHÔNG cho thêm đòn hay thêm lượt — nó nhân SÁT THƯƠNG CHIẾN PHÁP lên 1.6 lần trong thời gian còn hiệu lực. |
| `TerrainTag` | chọn | không gắn | `Plain` · `Mountain` · `Forest` · `Water` · `City` · `Pass` | Gắn chiến pháp này với MỘT địa hình, dùng cho các biến thể trong Skill2Variants của tướng. Đánh đúng địa hình đó thì đòn được nhân thêm theo JiachengMult. Bỏ trống = không gắn địa hình nào, và JiachengMult trở nên vô nghĩa. |
| `JiachengMult` | số | 1.0 |  | "Gia thành" — nhân sát thương khi địa hình trận đấu KHỚP với TerrainTag. 1.0 = không thưởng. Không khai TerrainTag thì không bao giờ khớp, nên số này nằm im. |
| `Program` | lồng | không khai | xem bảng Bước rule | **Danh sách** các đối tượng. CHƯƠNG TRÌNH RULE — danh sách các bước chạy lần lượt, mỗi bước là một câu "chọn ai → xét điều kiện → làm gì". Đây là cách khai chiến pháp linh hoạt, làm được những thứ Kind đúc sẵn không làm nổi (vd: chỉ đốt xe địch ở hai hàng đầu nếu chúng dưới 30% quân). Khai một bước trở lên thì Kind tự thành "Rule" và mọi giá trị Kind khai tay bị bỏ qua. |

## Bước rule

**File:** `chiến pháp → Program`

| Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa |
|---|---|---|---|---|
| `Scope` | chọn | EnemyActive | `EnemyActive` · `EnemyAll` · `AllySelf` · `AllyActive` · `AllyAll` | Chọn NGƯỜI hứng bước này: "EnemyActive" tướng địch đang ra trận · "EnemyAll" mọi tướng địch còn sống · "AllyAll" mọi tướng phe mình còn sống · "AllyActive" tướng phe mình đang ra trận. Còn "AllySelf" hiện CHẠY Y HỆT "AllyActive" — nó KHÔNG có nghĩa "chính tướng đang thi triển" như tên gọi gợi ý, mà cũng trả về tướng đang ra trận của phe mình. Hai cái này hiện không phân biệt được, đừng dựa vào sự khác nhau giữa chúng. Cứu chữa thì nhớ chọn phe MÌNH, không thì đi hồi quân cho địch. |
| `Rows` | chọn | FrontRow | `FrontRow` · `FrontNRows` · `AllRows` · `RowIndex` | Chọn HÀNG nào của người đã chọn ở trên: "FrontRow" chỉ hàng đầu · "FrontNRows" mấy hàng đầu (số hàng lấy từ RowCount) · "AllRows" tất cả các hàng · "RowIndex" đúng một hàng cụ thể (số thứ tự lấy từ RowIndex). |
| `RowCount` | số nguyên | 1 |  | Số hàng đầu bị quét — CHỈ dùng khi Rows = "FrontNRows". Đặt ở chế độ khác thì bị bỏ qua. |
| `RowIndex` | số nguyên | 0 |  | Số thứ tự hàng bị nhắm, đếm từ 0 (0 là hàng đầu) — CHỈ dùng khi Rows = "RowIndex". Đừng nhầm với trường Rows ở ngay trên: Rows chọn KIỂU, RowIndex mới là con số. |
| `TroopFilter` | danh sách | không lọc | `KyBinh` · `ThuongBinh` · `CungBinh` · `ChienXa` · `MuuSi` | Chỉ đánh vào các nhóm thuộc binh chủng liệt kê, vd ["ChienXa"] để chuyên trị xe. Bỏ trống = đánh mọi binh chủng. Nhớ "ThuongBinh" chứ không phải "BoBinh" — gõ sai thì cái tên đó lặng lẽ không lọc được gì, bước rule vẫn chạy nhưng trượt hết mục tiêu định nhắm. |
| `MaxGroups` | số nguyên | 0 → không giới hạn |  | Giới hạn số NHÓM bị dính, đếm từ đầu danh sách đã chọn. Để 0 = không giới hạn. Đặt 1 cho các đòn chỉ định đúng một nhóm. |
| `Condition` | chọn | Always | `Always` · `TargetHpBelowPct` · `TargetHpAbovePct` · `ActorMoraleFull` · `TerrainIs` · `TargetTroopPresent` · `Chance` | Cổng chặn — không thoả thì bước này bị bỏ qua (các bước khác vẫn chạy). "Always" luôn chạy · "TargetHpBelowPct"/"TargetHpAbovePct" mục tiêu dưới/trên ngưỡng quân · "ActorMoraleFull" mình đang đầy sĩ khí · "TerrainIs" đúng địa hình · "TargetTroopPresent" trong mục tiêu có mặt một binh chủng nào đó · "Chance" ăn may theo xác suất. |
| `CondValue` | số | 0 |  | Con số đi kèm điều kiện, ghi theo tỉ lệ 0–1: là NGƯỠNG QUÂN với TargetHpBelowPct/AbovePct (0.3 = còn dưới 30%), là XÁC SUẤT với Chance (0.25 = một phần tư số lần). Điều kiện khác thì không dùng tới. |
| `CondTerrain` | chọn | Plain | `Plain` · `Mountain` · `Forest` · `Water` · `City` · `Pass` | Địa hình cần khớp — CHỈ dùng khi Condition = "TerrainIs". Ở điều kiện khác thì bị bỏ qua. |
| `CondTroop` | chọn | CungBinh | `KyBinh` · `ThuongBinh` · `CungBinh` · `ChienXa` · `MuuSi` | Binh chủng cần có mặt — CHỈ dùng khi Condition = "TargetTroopPresent". Vẫn là "ThuongBinh" chứ không phải "BoBinh": gõ sai thì server im lặng dùng CungBinh và điều kiện xét nhầm binh chủng. |
| `Action` | chọn | Damage | `Damage` · `InstantKill` · `SetToHpPct` · `Confuse` · `Pushback` · `Heal` · `Buff` | Việc bước này làm: "Damage" gây sát thương · "InstantKill" xoá sổ nhóm ngay lập tức · "SetToHpPct" ép quân còn lại về đúng một tỉ lệ · "Confuse" gây hỗn loạn · "Pushback" thổi bay một số quân cố định · "Heal" hồi quân cho hàng đầu của MỤC TIÊU đã chọn ở trên (khác với Kind = "Heal" của chiến pháp đúc sẵn, cái đó luôn hồi cho chính người thi triển) · "Buff" tăng cường. LƯU Ý "Buff" hiện chạy Y HỆT "Heal" (cùng hồi quân theo HealScale) — chưa có hiệu ứng tăng chỉ số riêng, đừng trông đợi nó cộng sức đánh. |
| `PowerScale` | số | 1.0 |  | Hệ số mạnh yếu riêng của bước này, nhân vào sát thương — CHỈ dùng khi Action = "Damage". Cho phép làm chương trình kiểu "đánh hàng đầu thật mạnh (1.5) rồi vét các hàng sau nhẹ (0.4)". Số ≤ 0 bị coi như không khai và tự về 1.0, nên không thể dùng 0 để tắt sát thương của một bước. |
| `Dist` | chọn | EvenByHp | `EvenByHp` · `FocusFrontFirst` | Cách RẢI sát thương lên các nhóm đã chọn: "EvenByHp" chia theo quân số (nhóm đông chịu nhiều hơn, tổn thất trông đều tay) · "FocusFrontFirst" dồn hết vào nhóm đầu cho tới khi nó chết rồi mới sang nhóm sau (nhìn ra đòn xuyên phá). |
| `HpPct` | số | 0 |  | Tỉ lệ quân còn lại sau đòn, ghi 0–1 — CHỈ dùng khi Action = "SetToHpPct". Đặt 0.01 để vắt kiệt địch xuống sát mức chết mà chưa giết hẳn. |
| `ConfuseTurns` | số nguyên | 1 |  | Số hiệp gây hỗn loạn — CHỈ dùng khi Action = "Confuse". Cũng như ở chiến pháp đúc sẵn, hỗn loạn chỉ KHOÁ CHIẾN PHÁP của mục tiêu: nó vẫn đánh thường đúng mục tiêu, không mất lượt. |
| `PushbackTroops` | số nguyên | 0 |  | Số quân bị thổi bay — CHỈ dùng khi Action = "Pushback". Là con số quân TUYỆT ĐỐI, không phải phần trăm, và được rải theo Dist. |
| `HealScale` | số | 1.0 |  | Hệ số hồi quân, nhân vào sức đánh chiến pháp (TacticAtk) của người thi triển — dùng khi Action = "Heal" hoặc "Buff". Số ≤ 0 bị coi như không khai và tự về 1.0. |

## Màn chơi

**File:** `stages.json`

| Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa |
|---|---|---|---|---|
| `Id` **(bắt buộc)** | chữ |  |  | Khoá màn chơi, và đồng thời LÀ TÊN FILE kịch bản: Id "stage_quando" nghĩa là trận đánh thật nằm ở Server/data/stage_quando.json. Đổi Id mà quên đổi tên file thì bấm vào màn sẽ không tìm thấy kịch bản và game rơi về một trận mặc định dựng sẵn. |
| `Name` | chữ |  |  | Tên màn hiện trên thẻ, vd "Đại Chiến Quan Độ". |
| `Terrain` | chọn | không khai | `Plain` · `Mountain` · `Forest` · `Water` · `City` · `Pass` | Địa hình GHI TRÊN THẺ để người chơi biết trước. Đây CHỈ là nhãn quảng cáo — địa hình thật của trận nằm ở trường Terrain trong file kịch bản. Sửa một bên mà quên bên kia thì thẻ hứa một đằng, đánh ra một nẻo, và không có gì báo lỗi cả. |
| `DefenseNation` | chữ |  |  | Tên phe địch hiện trên thẻ, vd "Viên Thiệu". Cũng chỉ là nhãn: tên phe dùng trong trận lấy từ file kịch bản, phải tự giữ cho khớp. |
| `Desc` | chữ |  |  | Một dòng dẫn truyện trên thẻ, vd "200 — Tào vs Viên". Thuần trang trí. |
| `EnemyCount` | số nguyên | 0 |  | Số tướng địch KHOE trên thẻ. Con số này gõ tay, KHÔNG tự đếm từ file kịch bản — thêm tướng vào kịch bản mà quên sửa đây thì thẻ báo sai quân số địch. |
| `Locked` | đúng/sai | false |  | Bật thì màn bị khoá: thẻ hiện mờ và người chơi không bấm vào được. Dùng cho các màn chưa mở. |

## Kịch bản trận đánh

**File:** `scenario.json / <Id>.json`

| Trường | Kiểu | Mặc định | Giá trị hợp lệ | Ý nghĩa |
|---|---|---|---|---|
| `Terrain` | chọn | Plain | `Plain` · `Mountain` · `Forest` · `Water` · `City` · `Pass` | Địa hình THẬT của trận: "Plain" đồng bằng · "Mountain" vùng núi · "Forest" đất rừng · "Water" sông nước · "City" thành trì · "Pass" quan ải. Gõ sai tên thì server lặng lẽ đánh ở Plain.  **Địa hình TỰ NÓ KHÔNG LÀM GÌ CẢ — nó chỉ là cái công tắc.** Đổi từ "Plain" sang "Mountain" mà không tướng nào khai `TerrainBonus`, không chiến pháp nào gắn `TerrainTag`, và `EnableCityTower` không bật, thì trận đánh diễn ra GIỐNG HỆT tới từng con số — chỉ đổi mỗi chữ hiện trên màn hình. Đây là chỗ hiểu nhầm tốn thời gian nhất: người config đổi địa hình rồi ngồi chờ trận khác đi mà không có gì khác. Muốn địa hình có sức nặng thì phải khai một trong ba thứ trên. (Có bài test ghim lại sự thật này: `Doi_Dia_Hinh_Ma_Khong_Tuong_Nao_Khai_Thien_Phu_Thi_Tran_Danh_Y_HET_Nhau`.) |
| `Seed` | số nguyên | 20260630 |  | Hạt giống ngẫu nhiên. Cùng một hạt giống với cùng một đội hình thì trận đánh diễn ra GIỐNG HỆT NHAU tới từng con số — rất tiện để dựng lại đúng một tình huống khi đi soát lỗi. Muốn mỗi lần đánh mỗi khác thì đổi số này. |
| `OffenseNation` | chữ | Thục |  | Tên phe CÔNG hiện trong trận, vd "Thục". Chỉ là nhãn hiển thị, không đổi một con số nào. |
| `DefenseNation` | chữ | Ngụy |  | Tên phe THỦ hiện trong trận, vd "Ngụy". Cũng chỉ là nhãn hiển thị. |
| `EnableCityTower` | đúng/sai | false |  | Bật trụ tên công thành: phe thủ có tháp bắn tỉa phe công mỗi hiệp. CHỈ CÓ TÁC DỤNG KHI Terrain = "City" — bật ở địa hình khác thì không có gì xảy ra. |
| `AdvanceClashPct` | số | 0 → tắt |  | Tỉ lệ quân (0–1) mà hàng vừa tiến lên phải trả giá cho cú "va nhẹ" lúc đổi hàng: hàng đầu chết sạch, hàng sau xông lên và sứt mẻ một ít. Để 0 = TẮT hẳn, và đó là mặc định — bật lên sẽ làm lệch kết quả mọi trận cũ, nên chỉ bật cho từng màn cụ thể khi thật sự muốn. |
| `Offense` **(bắt buộc)** | lồng |  | xem bảng Tướng | **Danh sách** các đối tượng. Đội hình phe CÔNG — danh sách tướng, khai theo thứ tự ra trận. Ở màn chơi có cho người chơi chọn tướng thì danh sách này bị THAY bằng tướng người chơi chọn. |
| `Defense` **(bắt buộc)** | lồng |  | xem bảng Tướng | **Danh sách** các đối tượng. Đội hình phe THỦ — quân địch của màn. Đây là danh sách bị nhân lên theo độ khó: chọn độ khó cao thì quân số của từng tướng ở đây được nhân dày lên (Khó ×1.6, Địa Ngục ×2.4, Chiến Thần ×3.5). |
| `OffenseReserve` | lồng | không có | xem bảng Tướng | **Danh sách** các đối tượng. Quân dự bị của phe CÔNG (借兵 — "Mượn Binh"). Không ra trận ngay: khi bấm mượn binh thì tướng MẠNH NHẤT trong danh sách này được đưa vào cuối hàng chờ, và bị xoá khỏi danh sách dự bị. Bỏ trống KHÔNG có nghĩa là không mượn được: hết dự bị thì game tự dựng một tướng viện binh chung chung để đưa vào, nên nút Mượn Binh không bao giờ trống tay. Muốn kiểm soát viện binh là ai thì phải khai đủ ở đây. |
| `DefenseReserve` | lồng | không có | xem bảng Tướng | **Danh sách** các đối tượng. Quân dự bị của phe THỦ, dùng y như trên cho phía địch — kể cả chuyện bỏ trống vẫn có viện binh chung chung tự sinh ra. |


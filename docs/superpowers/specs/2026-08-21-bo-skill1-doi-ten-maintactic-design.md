# Bỏ `Skill1`, đổi `Skill2` → `MainTactic`

**Ngày:** 2026-08-21
**Trạng thái:** chờ duyệt
**Phạm vi:** hợp đồng dữ liệu tướng (client + server + gói tin mạng + file dữ liệu + tài sản Unity)

---

## 1. Vì sao làm

### 1.1 Hai cái tên đang nói dối về vai trò

`Skill1` và `Skill2` trông như "chiêu một, chiêu hai" — người soạn config đinh ninh khai
cái nào cũng được. Sự thật:

| | Có được tung trong trận không |
|---|---|
| `Skill2` | **Có.** [`Combatant.UseAble`](../../../Assets/Ctxd/Battle/Sim/Combatant.cs) đòi `Skill2 != null` mới cho xả |
| `Skill1` | **Không**, trên đường đánh tự động |

### 1.2 Hậu quả đã xảy ra thật: 5 bản ghi mất chiêu trong im lặng

Năm tướng chỉ khai `Skill1`, nên cả trận chỉ biết đánh thường:

| File | Tướng | Chiêu bị treo |
|---|---|---|
| `scenario.json` | huangzhong | `volley` |
| `scenario.json` | dianwei | `twinhalberd` |
| `stage_khanhvang.json` | zhangbao | `swarm` |
| `stage_khanhvang.json` | zhangliang | `arrows` |
| `stage_xichbich.json` | dianwei | `twinhalberd` |

**Bộ soát lỗi không hề kiểm cặp Skill1/Skill2** — grep `ConfigValidator.cs` không ra một
dòng nào. Đây đúng loại lỗi im lặng mà Bàn Công Cụ sinh ra để chặn, mà nó lọt.

Chú giải của `Skill1` trong `SchemaGeneral.cs` còn ghi sai nạn nhân: nó bảo "roster mặc
định đang mắc đúng lỗi này ở tướng huangzhong", nhưng trong `roster.json` huangzhong có
đủ cả hai. Nạn nhân thật nằm ở `scenario.json` và hai file màn.

### 1.3 Skill1 sống ở đâu (để biết xoá nó phải gỡ những gì)

| Nơi | Trạng thái thực tế |
|---|---|
| [`BattleRunner.cs:53`](../../../Assets/Ctxd/Battle/Sim/BattleRunner.cs) `RegisterTactic(c.Skill1)` | Cho `NextTacticId` nối tới. **Không dữ liệu nào đang dùng** — chuỗi duy nhất (`wushen_followup`) nằm trọn trong `Skill2Variants` |
| [`BattleSession.cs:102`](../../../Server/BattleSession.cs) `Skill2 ?? Skill1 ?? Default` | Server thật sự tung Skill1 khi thiếu Skill2. Nhưng `CanCast` trong gói tin lại đòi `Skill2 != null` → **hai đường mâu thuẫn nhau** |
| [`Snapshots.cs:132`](../../../Assets/Ctxd/Battle/Sim/Net/Snapshots.cs) `Skill1Id/Skill1Name` | Gửi qua mạng, client hiện tên dự phòng |
| `.wiki/wiki/open-questions.md` | GDD §3.4: chiêu-lúc-sĩ-khí-thấp, **chưa cài, điều kiện kích hoạt chưa chốt** |

Quyết định của chủ dự án: **bỏ hẳn**. Ý nghĩa GDD §3.4 nếu sau này làm thì thiết kế lại
từ đầu với điều kiện kích hoạt rõ ràng, chứ không giữ một ô trống mười tháng.

---

## 2. Phạm vi

### Trong phạm vi

- Xoá trường `Skill1` khỏi mọi tầng: DTO, sim, server, gói tin, schema, dữ liệu, tài liệu.
- Đổi `Skill2` → `MainTactic`, `Skill2Variants` → `TacticVariants` ở mọi tầng.
- Chuyển chiêu của 5 bản ghi ở §1.2 sang ô chính.
- Thêm luật soát lỗi chặn khoá cũ quay lại.

### Ngoài phạm vi (việc riêng, đặc tả riêng)

- **Cơ chế "chỉ hiện khi"** — ẩn các trường đang vô hiệu (8 ô vô hiệu khi tướng dùng
  `FormationId`, `ConfusionTurns` chỉ dùng khi `Kind = Confusion`…). Đây mới là thứ trả
  lời câu "config quá nhiều, loạn hết". Làm ngay sau đặc tả này.
- Cài chiêu-sĩ-khí-thấp theo GDD §3.4.
- Sửa mâu thuẫn `CanCast` vs `BattleSession.UseSkill` (§1.3) — sau khi bỏ Skill1 thì
  `Skill2 ?? Skill1 ?? Default` rút còn `MainTactic ?? Default`, mâu thuẫn tự hết.

---

## 3. Bảng đổi tên

| Cũ | Mới | Tầng |
|---|---|---|
| `GeneralDto.Skill2` | `GeneralDto.MainTactic` | hợp đồng JSON |
| `GeneralDto.Skill2Variants` | `GeneralDto.TacticVariants` | hợp đồng JSON |
| `GeneralDto.Skill1` | *(xoá)* | hợp đồng JSON |
| `Combatant.Skill2` | `Combatant.MainTactic` | sim |
| `Combatant.Skill2Variants` | `Combatant.TacticVariants` | sim |
| `Combatant.Skill1` | *(xoá)* | sim |
| `Combatant.Skill2ForTerrain()` | `MainTacticForTerrain()` | sim |
| `UnitSnapshot.Skill2Id/Skill2Name` | `MainTacticId/MainTacticName` | gói tin mạng |
| `UnitSnapshot.Skill1Id/Skill1Name` | *(xoá)* | gói tin mạng |
| `GeneralDefinition.skill2` | `GeneralDefinition.mainTactic` | tài sản Unity |
| `GeneralDefinition.skill1` | *(xoá)* | tài sản Unity |

**Chọn `MainTactic` chứ không phải `Tactic`** vì chủ dự án muốn chữ "chính" hiện ra ngay
trong tên. `TacticVariants` bỏ chữ "Main" vì biến thể vốn là biến thể *của* chiêu chính,
thêm nữa thành thừa.

---

## 4. Luật chuyển dữ liệu

Chạy trên 7 file trong `Server/data/`. Ba trường hợp, xử lý khác nhau:

| Trường hợp | Xử lý | Bản ghi |
|---|---|---|
| Chỉ có `Skill2` | Đổi tên khoá thành `MainTactic` | phần lớn |
| Chỉ có `Skill1` | **Nâng lên** thành `MainTactic` — tướng bắt đầu tung chiêu thật | 5 bản ghi ở §1.2 |
| Có **cả hai** | `Skill2` → `MainTactic`; `Skill1` **bị xoá** | `roster.json` huangzhong |

### 4.1 Một chiêu sẽ mất — nói trước cho rõ

`roster.json` › huangzhong có `Skill1 = volley` ("Liên Châu Tiễn") lẫn `Skill2 = volleyx`
("Bách Bộ Xuyên Dương"). Ô chính đã có chủ, nên **`volley` bị xoá khỏi roster**.

Đã kiểm: không `NextTacticId` nào trỏ tới `volley`, nên không đứt chuỗi nào. Bản cũ vẫn
nằm trong git nếu sau này muốn dựng lại thành một chiêu riêng.

### 4.2 Thứ tự bắt buộc

Đổi dữ liệu **cùng một lượt commit** với đổi code. Lệch nhịp một bên là server đọc file
bằng tên khoá mới, gặp khoá cũ, **bỏ qua không một lời** → tướng mất chiêu y như §1.2.

---

## 5. Chặn khoá cũ quay lại — báo LỖI, không phải cảnh báo

Newtonsoft mặc định **lờ đi khoá lạ**. Nghĩa là một file sót `Skill2` sẽ nạp trót lọt và
tướng lặng lẽ mất chiêu. Không chấp nhận được, vì đó đúng là con bọ ta đang đi diệt.

Hai lớp chặn:

1. **`ConfigValidator`** — thêm luật: gặp khoá `Skill1`, `Skill2`, `Skill2Variants` thì
   báo `IssueLevel.Error` (không phải Warning), kèm câu chỉ đường: *"`Skill2` là tên CŨ,
   đổi thành `MainTactic`. Để nguyên thì server bỏ qua và tướng này không tung chiêu nào."*
2. **`ScenarioLoader`** — gặp khoá cũ thì ghi log **lỗi** rồi **vẫn nạp tiếp phần còn lại**.
   Không dừng hẳn: một file màn hỏng không được kéo sập cả server, và người sửa cần thấy
   trận chạy sai để đối chiếu. Nhưng lỗi phải ra tới log, không được nuốt.

Giữ hai lớp cho tới khi cả ba điều kiện cùng đúng: (a) `grep -rn "Skill1\|Skill2"` trên
`Server/data/` ra 0, (b) chủ dự án xác nhận không còn bản chép tay nào ngoài repo, (c) đã
qua ít nhất một lần bàn giao dữ liệu mà không ai vấp. Chưa đủ ba thì giữ.

---

## 6. Tài sản Unity — cạm bẫy riêng

Sáu file `.asset` đang serialize `skill1`/`skill2`:

```
Assets/Ctxd/Sample/Generals/{ganning, guanyu, lvbu, zhangfei, zhaoyun, zhouyu}.asset
```

Đổi tên field C# mà không làm gì thêm thì Unity **âm thầm bỏ giá trị cũ** — sáu tướng mẫu
mất chiêu, không một dòng lỗi.

**Bắt buộc:** đặt `[FormerlySerializedAs("skill2")]` lên field `mainTactic`. Với `skill1`
thì xoá field và **kiểm lại từng file `.asset`** xem giá trị nó đang trỏ tới có phải chiêu
duy nhất của tướng đó không — nếu có, nâng lên `mainTactic` trước khi xoá.

---

## 7. Hiển thị trong Bàn Công Cụ

Sau khi đổi tên, form tướng chỉ còn **một** ô chiến pháp, nên không còn ai phải đoán
"chiêu nào mới là chiêu thật". Việc còn lại:

- Cập nhật `SchemaGeneral.cs`: xoá `FieldSpec` của `Skill1`, đổi tên hai cái kia, **viết
  lại `Desc`** — bản hiện tại vừa nói sai nạn nhân vừa mô tả một cơ chế sắp không còn.
- `Desc` mới của `MainTactic` phải nói thẳng: *đây là chiêu tướng thật sự tung; bỏ trống
  thì tướng chỉ đánh thường cả trận.*

---

## 8. Thay đổi NỘI DUNG game và cách kiểm chứng lại

Đây là phần rủi ro nhất, và nó không nằm ở code.

Bốn tướng địch **mạnh lên thật** sau khi được nâng chiêu:

| Màn | Tướng | Chiêu mới có |
|---|---|---|
| Khăn Vàng | zhangbao, zhangliang | `swarm`, `arrows` |
| Xích Bích | dianwei | `twinhalberd` |
| *(kịch bản mặc định)* | huangzhong, dianwei | `volley`, `twinhalberd` |

**Bắt buộc trước khi đóng việc:**

1. Chạy `dotnet test` — các test chốt kết quả trận (`Stage2CTests`, `EndToEndRuleTests`,
   `ScenarioRuleTests`…) nhiều khả năng đỏ. **Đỏ ở đây là đúng**, không phải hồi quy:
   trận đánh đã đổi thật. Đọc từng cái, xác nhận con số mới hợp lý, rồi mới chốt lại.
2. Đánh thử tay màn Khăn Vàng và Xích Bích, xem có còn thắng được không. Nếu độ khó nhảy
   quá mức thì đó là việc **cân bằng**, xử lý riêng — đừng lùi lại việc đổi tên.

---

## 9. Thứ tự thi công

Mỗi bước phải để repo ở trạng thái biên dịch được:

1. **Sim + DTO**: đổi tên trong `Combatant`, `GeneralDto`, `Snapshots`, `Protocol`; xoá
   `Skill1`. Sửa test cho xanh lại (chỉ đổi tên, chưa đổi dữ liệu).
2. **Server**: `ScenarioLoader`, `BattleSession` (`Skill2 ?? Skill1 ?? Default` rút gọn).
3. **Dữ liệu**: chạy chuyển đổi 7 file JSON theo §4.
4. **Schema + soát lỗi**: `SchemaGeneral`, luật chặn khoá cũ ở §5, `ConfigValidatorTests`.
5. **Tài sản Unity**: `FormerlySerializedAs`, kiểm 6 file `.asset`.
6. **Tài liệu**: `docs/config-reference.md` (sinh từ schema), `docs/formations-guide.md`,
   `.wiki/` — gồm cả gỡ mục Skill1 khỏi `open-questions.md` và ghi lại quyết định.
7. **Kiểm chứng**: §8.

---

## 10. Rủi ro và cách chặn

| Rủi ro | Chặn bằng |
|---|---|
| Sót một khoá cũ trong dữ liệu → tướng mất chiêu im lặng | Luật soát lỗi mức **Error** (§5) + log lúc nạp |
| `.asset` mất tham chiếu chiến pháp | `[FormerlySerializedAs]` + kiểm tay 6 file (§6) |
| Đổi tên lệch giữa schema và DTO | Test hai chiều `Bang_Tuong_Phu_HET_Field_Cua_GeneralDto` đã có sẵn — nó đỏ ngay |
| Sót chỗ đổi tên trong 57 file | Biên dịch + 13 file test là lưới đỡ; grep `Skill1\|Skill2` phải ra **0** ở code và dữ liệu (tài liệu lịch sử trong `docs/superpowers/plans/` và `.superpowers/` giữ nguyên — đó là biên bản của quá khứ, sửa là làm sai lịch sử) |
| Độ khó màn nhảy vọt ngoài dự tính | Đánh thử tay (§8.2); cân bằng là việc riêng |

---

## 11. Điều đã cân nhắc và bỏ

- **Giữ `Skill1` rồi chỉ ẩn đi trong form.** Bỏ, vì cái sai nằm ở mô hình dữ liệu chứ
  không ở giao diện: chừng nào trường còn đó thì còn có người khai vào rồi mất chiêu.
- **Tên `Tactic` thay vì `MainTactic`.** Khớp từ vựng code hơn (`TacticSpec`, `TacticAtk`),
  nhưng chủ dự án muốn chữ "chính" hiện ngay trong tên.
- **Khoá tiếng Việt (`SkillChinh`).** Sẽ là khoá tiếng Việt duy nhất giữa một rừng khoá
  tiếng Anh.
- **Nhận cả tên cũ lẫn tên mới một thời gian.** Nghe an toàn nhưng thật ra nguy hiểm: dữ
  liệu cũ chạy được thì không ai đi sửa, và ta ôm hai hợp đồng dữ liệu vô thời hạn. Thà
  báo lỗi to một lần.

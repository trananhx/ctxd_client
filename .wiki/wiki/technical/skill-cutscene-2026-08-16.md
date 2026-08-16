---
title: Cutscene chiến pháp — dải banner ngang như game gốc
category: technical
tags: [battle, ui, cutscene, tactics, reskin, art-mapping]
sources: [reference-gcld-client/decompiled/lua/game/battle/stategyEffect.lua, Assets/Ctxd/Battle/Sim/SkillCutscene.cs, Assets/Ctxd/UI/BattleHudUI.cs, Assets/Ctxd/Editor/UIForge.cs]
created: 2026-08-16
updated: 2026-08-16
---

# Cutscene chiến pháp (2026-08-16)

Chủ dự án chỉ ra client **thiếu và sai**: dùng chiến pháp phải bật **dải banner ngang** có tranh trận + vùng
đen ghi tên (vd "Triệu Vân — Long Thương Ngạo Thế"), như game gốc. Client cũ chỉ pop chữ giữa màn.

## Game gốc làm gì (`stategyEffect.lua:532-607`)

`createStategyAnimation` rẽ **hai nhánh theo phẩm chất tướng** (`arg_2_2`):

| Nhánh | Điều kiện | Trình diễn |
|---|---|---|
| **Banner** | `quality >= 4` (trừ vài id đặc biệt: CARSHILED, TEN_JUNLINTIANXIA, ZHIHENG, LIGNTNING, 8044/8045) | nền `res/ui/battle/stategyPic/{backgound}.png` (clamp `>6 → 6`) đặt giữa màn, `setFlipX(true)` khi `side=="def"`; chữ `stategyText_<tacticsId>.png` tại `(w*0.5, h*0.3)`; bust tướng `rmgr.getGeneralBust(leftPic/rightPic)` chạy `MoveBy(0.5s, ±50px)`; vệt tốc độ `SpeedEffect.plist` lặp; giữ **1.3s** rồi xoá banner → chạy FX chiêu |
| **Chỉ chữ** | còn lại | chữ tại `(w*0.5, h*0.3)`, `MoveBy(0.5s,-10px)` + `FadeOut(0.5s)` |

> [!info] Client cũ đang chạy ĐÚNG nhánh dưới cho MỌI chiến pháp — nên mọi chiêu trông như chiêu hạng bét.

## Kho art — banner nằm ngay trong repo, chỉ là không ai nối vào

- `res/ui/battle/stategyPic/*.png` **không** có trong bản rip (`md5("res/ui/battle/stategyPic/1.png")` =
  `845b3118…` vắng mặt cả trong APK lẫn `res.lua`) → art gốc nằm trên CDN.
- **Nhưng** `Assets/Resources/sprite/eff/Recruit/{1,3,5,7,9,11}.png` chính là 6 dải đó (899×243 / 831×243):
  vùng đen một bên, tranh trận bên kia. Trước nay chỉ dùng làm hero banner sảnh chính ([UIForge.cs](../../Assets/Ctxd/Editor/UIForge.cs) `BuildLobby`).
- Chúng **chưa từng vào `CtxdSpriteIndex`**: `SkinIndexForge.Folders` không quét `eff/` (thư mục đó vốn dành
  cho FX prefab bake qua `Generated/FX/`). Đã thêm `("eff/Recruit", false)` → key `eff/Recruit/<n>`.

Nội dung 6 dải (đã xem mắt) và ánh xạ sang `TacticEffectKind`:

| Nền | Tranh | Dùng cho |
|---|---|---|
| 1 | kỵ tướng cánh dang, sét đánh | **giác tỉnh** (`awakened`) |
| 3 | tướng vung đao, xoáy gió | `Damage` (mặc định) |
| 5 | kỵ binh ngựa trắng xung trận | `AoeDamage`, `Pushback` |
| 7 | bóng người dang tay giữa mưa tên | `Buff`, `Heal`, `Confusion` |
| 9 | đại quân công thành | `InstantTo1Hp`, `Rule` |
| 11 | biển lửa + thuyền chiến (Xích Bích) | `Fire` |

## Kiến trúc: quyết định tách khỏi vẽ

- **`Assets/Ctxd/Battle/Sim/SkillCutscene.cs`** — thuần C#, không `UnityEngine`, nằm trong cây `Sim/**` nên
  `dotnet test` compile được. Giữ `BannerIndex(kind, awakened)`, `NormalizeName()`, `SkillNameArtKey(name)`.
- **`BattleHudUI.ShowSkillCutscene(...)`** — phần vẽ: đặt nền, lật `localScale.x = -1` cho phe Thủ, đổi anchor
  cụm chữ sang mép đối diện, chân dung trượt vào 50px/0.5s, giữ 1.3s, fade 0.3s (bám timing gốc).
- **`ServerBattleDirector`** case `SkillCast/TacticCast` lấy tướng đang đánh qua `Active(side)` → truyền
  `DisplayName` + `DefId`. **Server không đổi gì** — mọi thứ suy ra từ dữ liệu sẵn có.

> [!tip] Vì sao `preserveAspect = false`
> 6 nền có 2 tỉ lệ (3.70 và 3.42). Để `preserveAspect` thì mép dải xê dịch theo từng ảnh, cụm chữ hết nằm gọn
> trong vùng đen. Khung cố định 1400×394 giãn ảnh <5% — mắt không thấy, đổi lại bố cục đứng yên với cả 6 nền.

## Ảnh thư pháp tên chiêu — `SkillNameMap` không còn rỗng

Ghi chú cũ ([[technical/ui-reskin-2026-08-05]]) kết luận "OCR thư pháp không đủ tin cậy" nên để bảng trống.
Thực tế **mô hình đọc ảnh đọc được** — `warSkillName/1008` = *Hỏa Kế*, `1007` = *Đất Trời Rung Chuyển*,
`1003` = *Hỏa Thiêu*, `10` = *Thương Lâm Tiễn Vũ*…

Hai đổi thay quan trọng:
1. **Tra theo TÊN, không theo id** — thứ tự id ảnh không khớp bảng tactic gốc (đã xác minh từ 2026-08-05).
   `NormalizeName` bỏ dấu + hạ chữ thường + bỏ khoảng trắng nên "hoa ke" / "HỎA KẾ" / "Hỏa Kế" đều khớp.
2. **Đọc sai thì vô hại** — không khớp tên → `SkillNameArtKey` trả null → rơi về chữ TMP. Rủi ro duy nhất là
   hai tên khác nhau bị đọc trùng, nên chỉ nạp mục đọc chắc.

## Đọc được 145 ảnh — bảng map hiện có

Đọc bằng 3 luồng độc lập (contact sheet 15 ô/sheet) + đối chiếu ngược với 28 tên chiến pháp trong dữ liệu
server. **Hai chiêu khớp thẳng roster**, cả 3 nguồn cùng kết luận và đã soi ảnh gốc phóng to xác nhận:

| Ảnh | Chữ | Chiêu trong game |
|---|---|---|
| `warSkillName/32` | *Võ Thần phụ thể* | Quan Vũ — chiêu giác tỉnh |
| `warSkillName/34` | *Hỏa thiêu liên doanh* | có trong `Server/data/*.json` |

Tổng cộng **47 tên** đã nạp (Công Kích, Phi Vũ, Mãnh Công, Đột Kích, Cuồng Bạo, Thương Lâm Tiễn Vũ, Hỏa Kế,
Xạ Tiễn, Thiết Kỵ Vô Song, Quyền Ngự Thiên Hạ, Xích Bích Hỏa Thần, Dục Hỏa Trùng Sinh…) — dùng được ngay khi
roster mở rộng. Kiểm trong Editor: **47/47 khoá tra ra sprite có thật**, 0 thiếu.

### Nguồn kiểm chứng mới: `decompiled/res/lang_zh_cn.lua`

File ngôn ngữ tiếng Việt của game gốc (6833 dòng) — **nguồn chuẩn để soát tên**, mạnh hơn OCR. Xác nhận độc
lập: *Hỏa Kế* (key 490126), *Xích Bích Hỏa Thần* (135641), *Dục Hỏa Trùng Sinh*. Trích mọi cụm `【…】` còn lộ
thêm tên gốc: 【Xích Diệm Mê Trận】(Chu Du), 【Võ Thần Giáng Lâm】, 【Diệt thế Bào Thét】, 【Bát Quái Trận】,
【Gặp Dữ Hóa Lành】, 【Bách Chiến Bách Thắng】, 【Hổ Báo Kỵ】.

> [!info] Ba ảnh "suýt khớp" — đã phân xử, KHÔNG đổi gì trong `Server/data`
> - `44`: soi phóng to 3× thấy rõ **"Kiếm Trận"** (赤焰剑阵), còn lang gốc ghi Chu Du dùng 【Xích **Diệm Mê**
>   Trận】 — **hai chiêu riêng biệt**, không phải một chiêu đọc sai. Đã nạp 44 dưới tên đúng của nó.
> - `1006` = *Xích Bích Hỏa Thần*: "Xích Bích Hỏa Công" trong `stages.json` là tên **MÀN**, không phải tên
>   chiêu — khác phạm trù, không liên quan.
> - `1030` = *Chung Cổ Loạn Minh* ≠ *Chiến Cổ Lôi Minh*: chữ đọc rõ, khác thật.

## Verify

- `dotnet test`: **141/141** (121 cũ + 20 test mới cho `SkillCutscene`).
- Play-test qua Unity MCP, console **0 lỗi**:
  - **End-to-end thật** (`stage_khanhvang`, server tự phát `SkillCast` qua TEST-API `UseSkill/ATT`):
    Quan Vũ giác tỉnh → nền `1` (kỵ tướng cánh dang + sét), chân dung `guanyu`, tên tướng vàng,
    **thư pháp "Võ Thần phụ thể" hiện đúng**. Ảnh: `Assets/Screenshots/cutscene_live_guanyu2.png`.
  - Phe Công — Triệu Vân / *Long Thương Ngạo Thế*: nền `5`, `flipX=1`, chưa có ảnh chiêu → chữ TMP
    (đúng thiết kế fallback). Ảnh: `cutscene_tuned.png`.
  - Phe Thủ — *Hỏa Kế*: nền `11`, `flipX=-1`, cụm chữ nhảy sang mép phải. Ảnh: `cutscene_def_hoake.png`.

> [!tip] Bắt khoảnh khắc cutscene khi chụp
> Cutscene chỉ sống ~1.8s nên chụp tay hầu như trượt. Cách dùng được: `StartCoroutine` một vòng canh
> `_cutGroup.alpha > 0.85` rồi `Kill` tween để đóng băng khung hình, sau đó mới chụp.

> [!question] Còn mở
> 1. 47/145 ảnh đã map; số còn lại đọc không chắc (nhiều cụm Hán-Việt nghi đọc lệch: "Vạn Tiễn Tính Phát"
>    có lẽ là *Tề Phát*, "Cô Hạ A Mông" có lẽ là *Ngô Hạ A Mông"). Soát tiếp bằng `lang_zh_cn.lua` sẽ chắc
>    hơn đọc ảnh.
> 2. Game gốc còn nhánh `beHold` (chiến pháp bị hoá giải): hiện bust tướng ĐỐI PHƯƠNG + chữ `stategyText_hold`.
>    Server chưa phát cờ này nên client chưa dựng.
> 3. Vệt tốc độ (`SpeedEffect.plist`) chưa có trong kho rip — cutscene hiện thiếu lớp vệt sau chân dung.

---
## Backlinks
- [[systems/tactics-and-rage]] — banner tên chiến pháp là pha trình diễn của hệ nộ/chiến pháp
- [[technical/ui-reskin-2026-08-05]] (supersedes phần "SkillNameMap rỗng chủ đích")
- [[technical/asset-system-mapping]] — `warSkillName`, `eff/Recruit`
- [[technical/battle-fx-system]] — FX chiêu chạy ngay sau khi banner tan
- [[sources/customer-battle-ui-spec-2026-06-27]] — mục "Cutscene kỹ năng" của khách

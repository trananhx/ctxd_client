---
title: Một ô chiến pháp duy nhất — bỏ Skill1, Skill2 → MainTactic
category: decisions
tags: [tactics, data-contract, migration, wire-protocol, silent-failure]
sources: []
created: 2026-08-21
updated: 2026-08-21
---

## Một ô chiến pháp duy nhất — bỏ Skill1, Skill2 → MainTactic

**Date**: 2026-08-21
**Decided by**: chủ dự án (chốt "bỏ Skill1, đổi tên, chuyển chiêu cho 5 tướng" khi được hỏi)
**Status**: active — đóng câu hỏi Skill1 trong [[open-questions]], sửa phần "dead field" của
[[systems/unit-entity-model]] và [[systems/tactics-and-rage]]

### Context

Tướng có hai ô chiến pháp tên `Skill1` và `Skill2`. Hai cái tên đánh số ấy không nói được
điều quan trọng nhất: **chỉ ô số 2 mới thật sự được tung ra**. Điều kiện xả chiêu
(`Combatant.UseAble`) đòi `Skill2 != null`; runner không có đường nào dẫn từ `Skill1` tới
`CastTacticChain`.

Hậu quả đã xảy ra và sống nhiều tháng: **5 bản ghi khai chiêu vào ô số 1 nên cả trận chỉ
đánh thường** — `zhangbao` và `zhangliang` (stage_khanhvang), `dianwei` (scenario +
stage_xichbich), `huangzhong` (scenario). Không có gì báo: `ConfigValidator` không hề kiểm
cặp Skill1/Skill2, và trong trận thì tướng không xả chiêu trông y như tướng chưa đủ nộ.

Chú giải của chính trường `Skill1` trong `SchemaGeneral.cs` còn chỉ sai nạn nhân — nó bảo
`roster.json` › huangzhong mắc lỗi này, trong khi bản ghi ấy có đủ cả hai ô.

`Skill1` không hoàn toàn chết: nó được `RegisterTactic` để `NextTacticId` nối tới, được
`BattleSession.UseSkill` dùng làm fallback, và được gửi qua gói tin (`Skill1Id/Skill1Name`).
Nhưng khảo sát dữ liệu cho thấy **không `NextTacticId` nào trỏ vào chiêu của `Skill1`** —
chuỗi duy nhất đang dùng (`wushen_followup`) nằm trọn trong `Skill2Variants`. Còn fallback
trong `UseSkill` thì **mâu thuẫn với `CanCast`** gửi cho client (cái này đòi có `Skill2`),
nên nó là một đường không tới được qua giao diện.

GDD §3.4 có khái niệm "chiêu lúc sĩ khí thấp", và `Skill1` từng được coi là chỗ dành sẵn cho
nó — nhưng **điều kiện kích hoạt chưa bao giờ được chốt**, nên ô ấy đã trống suốt.

### Options considered

1. **Giữ `Skill1`, chỉ ẩn khỏi form + thêm luật soát lỗi.** Ưu: không đụng hợp đồng dữ liệu.
   Nhược: cái sai nằm ở mô hình dữ liệu chứ không ở giao diện — chừng nào ô còn đó thì còn
   có người khai vào rồi mất chiêu.
2. **Bỏ `Skill1`, đổi `Skill2` → `MainTactic`.** Ưu: một ô, tên tự nói nó là cái chính, sai
   lầm "khai nhầm ô" trở thành bất khả. Nhược: đụng 57 file, đổi hợp đồng dữ liệu
   client–server, và làm 4 tướng địch mạnh lên thật.
3. **Nhận cả tên cũ lẫn tên mới một thời gian.** Nghe an toàn, thật ra nguy hiểm: dữ liệu cũ
   còn chạy được thì không ai đi sửa, và dự án ôm hai hợp đồng dữ liệu vô thời hạn.

### Decision

Phương án 2. Ô số 1 bị bỏ hẳn; nếu sau này làm chiêu-sĩ-khí-thấp theo GDD §3.4 thì thiết kế
lại từ đầu **kèm điều kiện kích hoạt rõ ràng**, chứ không giữ một ô trống chờ mười tháng.

Thực hiện:

- **Đổi tên**: `Skill2` → `MainTactic`, `Skill2Variants` → `TacticVariants` ở mọi tầng —
  `GeneralDto`, `Combatant`, `UnitSnapshot` (`Skill2Id/Name` → `MainTacticId/Name`),
  `GeneralDefinition` (tài sản Unity), schema, 7 file dữ liệu, tài liệu.
- **Bỏ hẳn**: `Skill1`, `Skill1Id/Skill1Name`, fallback trong `BattleSession.UseSkill`.
- **Chuyển nội dung**: 5 bản ghi chỉ khai ô số 1 được nâng chiêu lên ô chính →
  **4 tướng địch bắt đầu tung chiêu thật**. `roster.json` › huangzhong có cả hai nên ô số 1
  (`volley` — Liên Châu Tiễn) bị bỏ; không chuỗi nào trỏ tới nó.
- **Chặn tên cũ quay lại**: `ConfigValidator` gọi đích danh `Skill1`/`Skill2`/`Skill2Variants`
  ở mức **Error** kèm tên mới. Câu này **thay** câu "khoá lạ" chung chung chứ không thêm vào —
  kêu hai câu cho một chỗ sai làm người đọc tưởng có hai chỗ sai.
- **`[FormerlySerializedAs("skill2")]`** trên `GeneralDefinition.mainTactic`: sáu file
  `.asset` trong `Sample/Generals` vẫn ghi tên cũ trên đĩa, thiếu nó là Unity lặng lẽ nạp
  null và sáu tướng mẫu mất sạch chiến pháp.

### Consequences

- **Độ khó tăng thật** ở màn Khăn Vàng (zhangbao + zhangliang), Xích Bích (dianwei) và kịch
  bản mặc định (huangzhong + dianwei). Chưa đánh thử tay — cần chơi lại trước khi coi là cân.
- Bộ test không bắt được thay đổi độ khó này: các test trận đánh tự dựng Combatant trong mã
  chứ không nạp file màn. **Xanh hết KHÔNG có nghĩa là đã cân bằng.**
- Thêm lưới `Chien_Phap_Khai_Trong_File_Phai_Toi_Duoc_Tuong_Ma_Tung`: nạp dữ liệu THẬT và
  bắt lỗi lệch tên giữa khoá JSON và DTO — đúng loại lỗi Newtonsoft nuốt không kêu.
- Còn **6 tướng chưa bao giờ có chiến pháp** (`guanping`, `jiangwei`, `weiyan`, `simayi`,
  `zhanghe` trong scenario.json; `demo_bench2` trong stage_fxdemo.json). Không phải hệ quả
  của lần này — nhưng cần chủ dự án xác nhận là cố ý.

### Follow-up

- Cơ chế **"chỉ hiện khi"** cho Bàn Công Cụ: ẩn những trường đang vô hiệu (8 ô vô hiệu khi
  tướng dùng `FormationId`; `ConfusionTurns` chỉ dùng khi `Kind = Confusion`…). Đây là việc
  chủ dự án nêu cùng lúc, tách ra làm riêng.
- Chiêu-sĩ-khí-thấp GDD §3.4: nếu làm thì mở lại như một thiết kế mới.

**Đặc tả đầy đủ**: `docs/superpowers/specs/2026-08-21-bo-skill1-doi-ten-maintactic-design.md`

---
## Backlinks
- [[open-questions]] — câu hỏi Skill1 (q-20260630-01 mục 1) đóng bởi quyết định này
- [[systems/unit-entity-model]] — callout "Skill1 là dead field" được thay bằng quyết định này
- [[systems/tactics-and-rage]] — mục "chiêu lúc sĩ khí thấp" trỏ tới đây
- [[technical/ctxd-architecture]] — danh sách follow-up trỏ tới đây
- [[technical/client-server-architecture]] — đổi hợp đồng dữ liệu client–server (see also)

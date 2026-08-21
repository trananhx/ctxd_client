---
title: Hình dáng đội hình — một nguồn sự thật từ server (bỏ enum RowShape)
category: decisions
tags: [formation, server-authoritative, data-driven, migration, wire-protocol]
sources: []
created: 2026-08-20
updated: 2026-08-20
---

## Hình dáng đội hình — một nguồn sự thật từ server

**Date**: 2026-08-20
**Decided by**: chủ dự án (chốt phương án "xoá trắng đường cũ" khi được hỏi A/B)
**Status**: active — supersedes phần G2 của [[technical/battle-fx-system]]

### Context

Độ cong cánh cung tồn tại ở **hai nơi**: tướng đi đường `FormationId` lấy toạ độ bake sẵn
trong `formations.json`, còn tướng đi đường enum `RowShape` chỉ được server phát cờ
"hàng này cong" rồi **client tự quyết cong bao nhiêu** bằng `bowDepth`/`wingOffset` trên
Inspector của `ServerBattleDirector`. Hai nguồn sự thật trùng giá trị (0.55/2.4) nên không ai
nhận ra — tới khi chỉnh một bên mà bên kia không đổi. Chủ dự án yêu cầu: *"chỉ muốn 1 nguồn
sự thật trả từ server về"* — khớp triết lý server-authoritative của
[[technical/client-server-architecture]].

### Options considered

1. **Server-bake giữ cú pháp tắt** — JSON vẫn cho khai `RowShape`, server tự quy ra preset
   rồi gửi toạ độ. Ưu: data không phải sửa. Nhược: data format vẫn 2 cách khai cùng 1 thứ.
2. **Xoá trắng đường cũ** — data chuyển hết sang `FormationId`, enum chết toàn bộ từ JSON
   tới render. Ưu: một khái niệm duy nhất; dọn nhiều code nhất. Nhược: sửa ~5 chỗ data, cần
   2 formation mới.

### Decision

Phương án 2 — xoá trắng. Thư viện toạ độ vốn được thiết kế để thay enum (ô `Neo` ghi thẳng
trong code "tái hiện hàng CÁNH mà không cần enum"), nên đây là hoàn tất công cuộc đã bắt đầu.

Thực hiện:
- **Data**: thêm `canhcung3` (3×3) + `tachcanh` (3/3/2 Neo trái/2 Neo phải) vào
  `formations.json`; 4 stage + Trương Phi (roster) chuyển sang `FormationId`.
- **Sim/Server**: xoá `enum RowShape`, `GroupStyle.RowShape/RowShapes`, `Row.Shape`,
  `RowSnapshot.Shape`. `GeneralDto` giữ 2 property bẫy **private + `[JsonProperty]`** — data
  cũ còn khai là bị **cảnh báo rồi bỏ qua** (chống nuốt im lặng), nhưng schema/Workbench
  không chào trường chết.
- **Client**: `BattleSideField` xoá nhánh uốn cung/neo cánh + hệ `arcMode`;
  `ServerBattleDirector` xoá `bowDepth`/`wingOffset` khỏi Inspector.
- **Phantom fix kèm theo**: `ClonePhantom` từng dựng lại bằng `Uniform()` → ảo ảnh của tướng
  thư viện mất sạch hình. Nay **deep-copy cấu trúc hàng/ô** (toạ độ + binh chủng + cách vẽ),
  quân vẫn chia đều như cũ.
- **Validator**: khai `RowShape`/`RowShapes` ở bất kỳ tướng nào → Warning "đường ĐÃ BỎ".

### Consequences

- Client không còn giữ bất kỳ công thức hình dáng nào — đổi hình đội hình là sửa
  `formations.json`, có hiệu lực trận sau, không đụng Unity.
- Bằng chứng tương đương: test tạm (throwaway, đã xoá cùng enum) so đường cũ vs thư viện
  trên cùng tướng — cùng số hàng/nhóm/quân/binh chủng; toạ độ preset khớp hằng số công thức
  cũ (bowDepth 0.55, wingOffset 2.4, bước cánh 0.8). Harness: 728/728 pass, selftest OK,
  validator SẠCH, Unity compile 0 lỗi.
- `FormationShapeTests` viết lại thành lưới chốt: toạ độ file thật = hằng số cũ; toạ độ sống
  qua wire; phantom sao chép nguyên hình; data cũ bị bỏ qua an toàn.
- Canary schema hạ 20 → 18 trường có Allowed (2 trường enum rời bảng).
- `docs/config-reference.md` tái sinh bằng `gendocs`; hướng dẫn người config:
  `docs/formations-guide.md`.

---
## Backlinks
- [[technical/battle-fx-system]] — phần G2 bị supersede bởi quyết định này
- [[systems/battle-system]] — mô hình "shape theo tình huống" nay mã hoá bằng X/Y ↔ EX/EY
- [[decisions/battle-geometry-server-model-2026-06-30]] — nền server-authoritative mà quyết định này hoàn tất

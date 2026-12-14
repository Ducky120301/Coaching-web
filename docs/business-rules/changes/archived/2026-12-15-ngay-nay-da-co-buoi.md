---
state: Archived
type: change
date: 2026-12-15
feature: hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
br: BR-f11-hom-nay-lich-dinh-duong-016
source: to-spec
---

# Rule change — Dời vào ngày đã có buổi báo "Ngày này đã có buổi."

> **Feature:** features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature · **Rule:** @BR-f11-hom-nay-lich-dinh-duong-016 · **Type:** Thay đổi

## What changed
- **Was:** câu báo "Ngày đó đã có buổi tập.".
- **Now (spec):** câu báo "Ngày này đã có buổi.", cả khi hai lần dời trùng (BR-f14-chinh-hanh-vi-nho-007). Câu rule F11 giữ nguyên. Evidence: `docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md`.

## Attribution
- **Why:** chạy thử F08–F13 (`.kv/sdd/minors-batch-triage.md`); PO chốt theo đề xuất 15/12/2026, PO ủy quyền.

## Living doc reference
- `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` — Rule @BR-f14-chinh-hanh-vi-nho-007 (tag @ignore @chua-lam-f14 cho tới khi code xong)

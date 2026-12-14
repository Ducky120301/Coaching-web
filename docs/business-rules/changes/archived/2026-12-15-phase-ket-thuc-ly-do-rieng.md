---
state: Archived
type: change
date: 2026-12-15
feature: hoc-vien/nhat-ky/nhat-ky-checkin.feature
br: BR-f12-nhat-ky-checkin-003
source: to-spec
---

# Rule change — Ghi buổi mới khi phase Đã kết thúc báo lý do riêng

> **Feature:** features/hoc-vien/nhat-ky/nhat-ky-checkin.feature · **Rule:** @BR-f12-nhat-ky-checkin-003 · **Type:** Thay đổi

## What changed
- **Was:** phase Tạm dừng và Đã kết thúc cùng lý do "Phase đang tạm dừng, không ghi được buổi mới." (Scenario Outline hai dòng).
- **Now (spec):** phase Đã kết thúc có lý do "Phase đã kết thúc, không ghi được buổi mới." (BR-f14-chinh-hanh-vi-nho-002); Outline của BR-f12-nhat-ky-checkin-003 chỉ còn dòng tạm dừng. Evidence: `docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md`.

## Attribution
- **Why:** chạy thử F08–F13 (`.kv/sdd/minors-batch-triage.md`); PO chốt theo đề xuất 15/12/2026, PO ủy quyền.

## Living doc reference
- `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature` — Rule @BR-f14-chinh-hanh-vi-nho-002; Outline @BR-f12-nhat-ky-checkin-003 bỏ dòng "đã kết thúc" (tag @ignore @chua-lam-f14 cho tới khi code xong)

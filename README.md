# FF Showcase

FF Showcase is a local-first Windows desktop application for capturing user-selected BlueStacks screens and generating Free Fire account showcase posters.

## Project documents

- `PRD.md` — product requirements and MVP scope.
- `TECH_STACK.md` — technology choices, architecture, and implementation sequence.
- `.cursor/rules/ff-showcase.mdc` — project rules for Cursor.

## Current milestone

**Phase 1 — Technical Prototype / Prototype 001**

Detect BlueStacks, track its client area, show a floating button, capture a frame on click, and save a PNG locally.

## Important boundary

The app does not modify game files, inspect or modify process memory, intercept packets, call game APIs, automate gameplay, or collect Garena credentials.

## First development task

Create a minimal WPF application using C# and .NET 10, build it, and run it before implementing window detection.

# FF Showcase Overlay — Product Requirements Document

**Version:** 0.2 (MVP planning baseline)  
**Status:** Draft  
**Target platform:** Windows 10/11  
**Primary emulator:** BlueStacks  
**Product type:** Local-first Windows desktop application

---

## 1. Product summary

FF Showcase helps Free Fire account sellers create clean, consistent account showcase posters without repeatedly leaving BlueStacks to manually select and upload screenshots.

The user remains in control of navigation inside Free Fire. FF Showcase provides a floating overlay attached to the BlueStacks window, captures selected screen regions, organizes the captured images, detects obvious duplicates and junk, and exports a poster using reusable templates.

The application must not interact with the game through memory editing, packet manipulation, game APIs, automation that plays the game, or Garena account credentials.

## 2. Problem statement

Sellers commonly need to show several aspects of an account, such as:

- Account profile and overview.
- Character outfits and wardrobe items.
- Weapon collection and upgraded weapons.
- Highlight images.
- Shop details such as price, account code, QR code, logo, and watermark.

Current manual workflows are slow and inconsistent. Screenshots may overlap, include empty or unsuitable cells, have clipped edges, or require repeated manual layout work.

## 3. Goals

### MVP goals

1. Detect a running BlueStacks window and track its position and size.
2. Show a small floating AssistiveTouch-style control associated with that window.
3. Capture the BlueStacks window or calibrated regions on user request.
4. Crop wardrobe and weapon grids using saved calibration presets.
5. Organize captured images in a local staging queue.
6. Provide basic duplicate and junk detection with user override.
7. Render consistent posters from JSON-driven templates.
8. Export high-resolution PNG files locally and copy the result to the clipboard.

### Success metrics

| Metric | MVP target |
|---|---:|
| Time to poster | Under 90 seconds after calibration for a typical account |
| Clean export rate | At least 85% of exports need no manual cleanup in an image editor |
| Export time | Under 3 seconds for a typical 60–120 tile poster on the agreed reference PC |
| Capture processing | Under 500 ms for a typical grid capture, excluding OS capture latency |
| First-week usage proxy | Test sellers export at least 3 posters per session |

These targets must be measured on a documented reference machine and representative BlueStacks configurations.

## 4. Target users

### Primary: shop owners and account resellers

- Create approximately 5–30 account posters per day.
- Need speed, consistency, shop branding, and repeatable layouts.
- Need to show many wardrobe and weapon items without spending time in Photoshop.

### Secondary: individual sellers

- Create approximately 1–2 posters per account.
- Prefer a compact showcase emphasizing rare outfits and upgraded weapons.

## 5. Product principles

- **User-controlled capture:** The user navigates the game; the app captures only on explicit user action.
- **Speed over full automation:** Do not build a game-playing bot.
- **Clean by default, reversible by the user:** Flag likely junk and duplicates, but allow the user to restore or keep them.
- **One renderer, many templates:** Use a shared renderer driven by JSON layout configuration.
- **Local-first:** Captures, settings, and exports remain on the user's machine in the MVP.

## 6. MVP scope

### FR-1. BlueStacks window detection and overlay

- Detect supported BlueStacks top-level windows.
- Identify the correct emulator window rather than relying only on a process name.
- Track the target window's client rectangle, position, size, visibility, and minimized state.
- Keep the overlay aligned when the target window moves or resizes.
- Respect Windows DPI scaling, including Per-Monitor DPI changes.
- Hide the overlay when BlueStacks is minimized or no longer eligible.
- Provide a small always-on-top floating button.
- Transparent regions of the overlay must not block mouse input; the actual button must remain clickable.
- Avoid forcing the overlay above unrelated applications when BlueStacks is not the active target.

**Acceptance criteria**
- Moving and resizing BlueStacks keeps the overlay aligned.
- Minimizing BlueStacks hides the overlay; restoring it brings the overlay back.
- Switching to an unrelated app follows the defined focus/visibility policy.
- Overlay interaction does not prevent normal interaction with the game window outside the button.

### FR-2. Quick capture menu

Clicking the floating button opens a compact menu with:

- Capture Profile.
- Capture Wardrobe Grid.
- Capture Weapon Grid.
- Capture Highlight.
- Open Staging Tray.

The MVP capture flow is assisted: the user navigates to the relevant game screen and then requests a capture.

### FR-3. Calibration

- Let the user define capture regions by dragging a rectangle over a preview.
- Store coordinates as normalized percentages relative to the BlueStacks client area, not as fixed desktop pixels.
- Support separate presets for Profile, Wardrobe Grid, Weapon Grid, and Highlight.
- Store the emulator/client dimensions and relevant metadata with each preset.
- Allow recalibration and reset.
- Do not assume that one preset works across every BlueStacks resolution, aspect ratio, or game UI scale.

### FR-4. Capture and image processing

- Capture the selected BlueStacks content on user request.
- Crop configured regions or grids.
- Save original captures and derived tiles in a local project/session folder.
- Keep image processing off the UI thread.
- Use perceptual hashing to suggest likely duplicates.
- Detect likely empty tiles using simple image statistics.
- Flag suspicious borders, clipped cells, or partial tiles where practical.
- Never silently delete suspected junk; user can review, keep, hide, or delete it.

### FR-5. Staging queue

- Show capture progress and a checklist for Profile, Wardrobe, Weapons, and Highlights.
- Display tile thumbnails.
- Support delete, reorder, and simple tags such as `TÓC`, `ÁO`, `QUẦN`, `SÚNG VIP`.
- Allow duplicate candidates to be compared and kept or removed.
- Allow hidden junk candidates to be restored.
- Show capture group/source information so users can understand where each tile came from.

### FR-6. Shop information and branding

Allow the user to enter:

- Account code or nickname.
- Price or a short label such as `CÓ FIX`.
- Shop logo.
- QR image.
- Watermark text or image.

The app must not invent or infer account price. User-entered values are displayed as provided.

### FR-7. Template engine and export

MVP includes three base layouts and up to ten configuration variants:

1. **VIP Full-Stack:** dense, multi-section catalog layout.
2. **Shop Grid:** compact wardrobe and weapon-focused layout.
3. **Highlight Poster:** short-form layout emphasizing a few selected items.

Template configuration should support:

- Canvas dimensions and background.
- Colors, borders, spacing, and typography.
- Grid columns and tile sizing.
- Section visibility and ordering.
- Badges and labels.
- QR/logo/watermark placement.
- Overflow behavior.

Overflow rules:
- If content exceeds capacity, suggest a larger variant or display a `+N` indicator.
- If a section has no content, collapse or hide it rather than rendering a large empty block.
- Avoid stretching tiles disproportionately.

Export:
- High-resolution PNG.
- Save to a user-selected local folder.
- Copy exported image to clipboard.
- Use deterministic rendering so the same input and template produce the same output.

## 7. End-to-end user flow

1. User opens BlueStacks and launches Free Fire.
2. User launches FF Showcase.
3. FF Showcase detects BlueStacks and displays the floating control.
4. User navigates to the account profile and selects Capture Profile.
5. User navigates to the wardrobe, scrolls, and captures one or more grid screens.
6. User navigates to the weapon collection and captures one or more grid screens.
7. User optionally captures highlights.
8. User opens the staging tray, reviews duplicates and flagged tiles, and adjusts ordering/tags.
9. User enters account/shop details and selects a template.
10. User exports a PNG and optionally copies it to the clipboard.

## 8. Non-functional requirements

### Performance
- Capture and image processing must not freeze the UI.
- Use background tasks for image processing and export.
- Establish performance baselines on a reference machine before claiming targets.

### Reliability
- Handle BlueStacks closing, restarting, minimizing, resizing, and changing monitor.
- Handle capture failures gracefully.
- Keep local diagnostic logs.
- Do not crash the overlay if an image is large or malformed.

### Privacy and security
- No game credentials, cookies, or account tokens.
- No memory reading/writing, packet interception, or game API access.
- No upload or cloud processing in MVP.
- Store captures and settings locally.
- Explain where local captures and exports are stored.

### Compatibility
- Initial target is Windows 10/11 x64.
- Initial supported emulator is BlueStacks.
- Other emulators are out of scope until the BlueStacks flow is stable.

## 9. Explicit non-goals for v0.1

- Automatic gameplay, auto-clicking through game menus, farming, or bot behavior.
- Modifying game files, process memory, packets, or network traffic.
- Accessing Garena APIs or credentials.
- Guaranteed OCR or 100% automatic item classification.
- Guaranteed automatic identification of all collaboration/crossover items.
- Automatic market pricing or account valuation.
- Cloud sync, multi-device collaboration, order management, or payment processing.
- Supporting every Android emulator.

## 10. Technical risks and validation priorities

| Risk | Why it matters | Required validation |
|---|---|---|
| BlueStacks window identification | Emulator may expose multiple related windows/processes | Identify the correct top-level and client window |
| GPU-rendered capture | Some capture methods may return black or incomplete frames | Test Windows Graphics Capture against real BlueStacks content |
| DPI and coordinate conversion | Incorrect coordinate spaces cause misaligned crops | Test 100%, 125%, 150%, and multi-monitor movement |
| Overlay hit testing | A transparent overlay can accidentally block game input | Make transparent areas click-through while keeping the button interactive |
| Window lifecycle | BlueStacks may restart or replace its window handle | Re-detect and reattach safely |
| Grid variation | UI scale and screen dimensions affect cell geometry | Store calibration by emulator/client configuration |

Do not assume `PrintWindow` is a reliable fallback for GPU-rendered content. Treat capture method selection as an early technical spike and document observed behavior.

## 11. MVP acceptance gate

The MVP is ready for a small seller pilot when:

- BlueStacks is detected reliably on the agreed test setup.
- Overlay follows move/resize and handles minimize/restore.
- User can capture a visible BlueStacks frame without black or missing content on the reference setup.
- Calibration can be saved and reused.
- Grid captures can be split into tiles.
- Duplicate/junk flags can be overridden by the user.
- At least one template can render a complete poster; all three base layouts are required before declaring the full MVP complete.
- PNG export and clipboard copy work.
- The app does not require game credentials or modify/interact with game internals.

## 12. Delivery roadmap

### Phase 1 — Technical Prototype
- Detect BlueStacks window.
- Track client rectangle and lifecycle.
- Display floating overlay.
- Capture a frame and save PNG.
- Validate DPI and GPU capture behavior.

### Phase 2 — Capture and image processing
- Calibration.
- Region/grid crop.
- Tile queue.
- Duplicate and junk suggestions.

### Phase 3 — Poster renderer
- JSON template schema.
- Three base layouts.
- Branding and shop information.
- PNG export.

### Phase 4 — App integration
- Quick menu.
- Staging tray UI.
- Settings and local session management.
- Clipboard integration.

### Phase 5 — Pilot and optimization
- Compatibility testing.
- Performance measurement.
- Seller usability testing.
- Clean-rate and time-to-poster measurement.

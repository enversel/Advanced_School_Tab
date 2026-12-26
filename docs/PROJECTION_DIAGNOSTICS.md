# Camera projection compatibility and diagnosis

## Evidence and scope

A player reported that the AST Education panel/filters mounted but no school labels appeared.
The v0.1.0 log confirms that school/road/student data were collected (including 437 tracked
households and 2,291 coverage bars), but rendered visible counts were **0**. That is consistent
with a projection/visibility error; it does not prove any particular installed mod is at fault.

The previous code selected the Cohtml UI rendering camera and reconstructed a projection matrix
from its Transform. A UI, preview, or custom camera need not match the actual gameplay view.
A customized view matrix may also differ from the camera Transform. The replacement reads
`Game.Rendering.CameraUpdateSystem.activeCamera` for every projection pass; only if that camera
is absent/disabled/has an unusable viewport does it consider the enabled, non-texture
`Camera.main`. It never uses the Cohtml camera for world-point projection.

- School and roof-bar anchors remain authoritative world-space ECS coordinates. They are
  converted with Unity's `Camera.WorldToViewportPoint`, mapped through the camera's normalized
  viewport rect and Y-inverted for the full-screen UI. Reject nonfinite data, points behind
  the camera, and points outside the viewport/display. No raycast or occlusion/depth filtering
  is introduced, so a school behind other buildings can still have a label.
- Residence highlights use `GeometryUtility.CalculateFrustumPlanes(camera, planes)` on the
  same active gameplay camera. UI aggregation, layout, protected native panels and coverage
  calculation are unchanged.
- Native school marker suppression is conditional on the projection result and a separately
  mounted/measurable AST world-label layer (not merely the Education filter mounting).
  If no labels can project, the UI receives nothing, all labels are excluded by layout,
  no measurable rendered badge is observed, or label UI heartbeat expires (>5s), native
  markers are immediately restored. A deliberately empty filter remains hidden only when
  the camera, UI and filter state are healthy. A short 0.25s healthy debounce limits
  redundant native marker cluster rebuilds on viewport boundaries. This does not force
  other mods' markers to reappear or hide their UI; only flags actually changed by AST are
  restored. Probe messages echo a health/context generation carried by the projected
  label data itself; stale receipts after camera/context/filter or all-visible/none-visible
  transitions are ignored. The generation is not incremented for every camera pan or
  ordinary count change.

## Log record formats

The following new lines are state-transition/heartbeat diagnostics, not per-building
records. At least 2 seconds between same-stream logs and at most one unchanged-state
heartbeat every 60 seconds; first logs on world/context entry are immediate. UI probes run
while the AST world HUD is mounted (including camera movement) at 1.5s, and report on
zero/nonzero feed/layout transitions as well.

| Prefix | Evidence |
|---|---|
| `AST label projection:` | selected gameplay/fallback camera source, name, instance ID, type, normalized/pixel viewport rectangle, screen size, target display/texture, FOV/orthographic mode; former UI camera identity for comparison only; context, filter mask, selected entity index/version; registered/eligible/filtered/invalid counters, number successfully projected, each reason for rejection and one world→viewport coordinate sample. |
| `AST coverage bars:` | same camera and viewport/rejection diagnostics for roof anchors; count/total known residences or pending coverage result. |
| `AST overlay:` | number of residence highlights within the native frustum, camera and one world→viewport sample; if actual camera or frustum invalid, reason explicitly reports unavailable/invalid. |
| `AST marker decision:` | panel mount, camera identity, label counts and source/placement/DOM-mounted badge counts, measured HUD layer size, UI heartbeat and reason for holding/restoring/suppressing AST-managed native prefab flags. |

The UI DOM count is a **drawable sample**, not a claim that every badge is visually
unobstructed: it counts mounted badge nodes only if at least one of the first eight
has measurable dimensions and a nonhidden style. Gameface's DOM/layout implementation
must still be verified in game.

### If labels remain missing

1. Check the label projection line. `registered=0` means data enumeration failed; compare
   `eligible`, `filtered`, `invalid` to the chosen filters and selected school. `eligible>0`
   plus `projected=0` identifies camera/coordinates/filtering **before** Gameface; invalid
   viewport or behind/outside reject counts and sample values distinguish these cases.
2. If `projected>0` but `labelUI received=0`, investigate the binding and matching DLL/MJS
   version. If received is positive but `laidOut=0`, inspect the window and UI exclusion
   rectangles. If laid out is positive but `rendered=0`, check the label-layer styles and
   Gameface mounting/rendering. `heartbeat=false` means the renderer probe is absent/stale.
3. If a valid drawable badge is reported yet it isn't visually present, inspect the UI
   compositor/layer order and screenshots. This is not a C# world-projection diagnosis.
4. Compare `suppressedPrefabs` with the requested suppression and reason. `0` when the
   camera/HUD is unavailable is the expected safe fallback; ensure the native school
   markers actually return in game. Other mods may independently hide native markers.

## Validation

`dotnet run --project .\Tests\ProjectionFixtures\ProjectionFixtures.csproj -c Release`
tests active-camera preference and fallback, normalized viewport mapping/rejection, fail-safe
marker policy and bounded log transitions with mocked SDK shapes. It is not an actual SDK build.

Windows: use a copied save and existing BUILD.md process; verify all of the following:

- Education open/close and school filter combinations including all off, then re-enable.
- Zoom, pan, several map positions, different screen sizes/resolutions, and, if available,
  custom/first-person/cinematic camera transition then back to regular gameplay.
- Same-tier aggregation and mixed tiers, labels behind nearby buildings, edge/panel overlap,
  school selection/household highlights and placement roof bars.
- Pause, save/reload, close/reopen education, switch other info views and cancel placement.
- If there is still a label problem, attach only the relevant projection/marker lines for
  10–20 seconds of zooming/panning/filter toggles from `AdvancedSchoolTab.Mod.log`.
  No screenshots of personal information or exhaustive playset list needed as the first step.

This change is a compatibility improvement and safe fallback, not a proven fix on the
affected player's hardware; the actual game camera and Gameface must be tested.

## Round 94 — Voice clips: rolling-buffer semantics (Sans, 2026-11-22)

Sans: the 25 s voice clip on mod calls and reports was a
coin flip, worst in young lobbies - "make it a rolling
buffer so if the lobby's under 25s it works."

What the code actually did (FalconVoiceTap.BuildClipWav,
round 29): capture WAS a per-player ring, but the mix was
placed on a fixed 25 s canvas anchored at WALL-CLOCK now:
each buffer's endPos = len - (now - lastWriteDsp) * rate.
A quiet gap between the last words and the report pushed
buffers off the canvas (every dest < 0), the mix peaked
at zero, and the clip returned null. The report and ban
guns then swallowed the null silently (the mod-call path
at least posted its round-44 diagnostic). Compounding
it, the static buffer dict was never reset between
rooms: actor numbers are per-room, so a reused number in
a new lobby inherited the previous room's ring.

### The fix
- BuildClipWav anchors the timeline at the LAST SPEECH
  captured (max lastWriteDsp across buffers), not now.
  Every buffer is placed relative to that anchor, so a
  gap between the last words and the report can no
  longer push audio off the end. The clip is the last
  25 s OF VOICE, ending at the most recent sample.
- The silent head is trimmed: the WAV spans only the
  covered audio. A lobby with 6 s of speech yields a
  ~6 s clip instead of a padded file or a failure.
- FalconVoiceTap.ResetAll() clears every ring's
  counters; FalconStaffNet calls it from OnJoinedRoom
  and OnLeftRoom - the same per-room rule the file
  already applies to loud/size state.
- Report gun and ban gun now post the round-44-style
  diagnostic ("(report voice clip unavailable - no
  speech captured; N taps, M samples captured)") when a
  clip genuinely has nothing, instead of vanishing.

Unchanged: the taps, the 0.25 s binding sampler, the
decimation, the WAV format, the upload path, and the
mod-call flow.

### Files
- FalconMod/FalconStaff/FalconVoiceTap.cs (edited)
- FalconMod/FalconStaff/FalconStaffNet.cs (edited)
- FalconMod/FalconStaff/FalconStaffHandMenu.cs (edited)

ROUND 95 (2026-11-23): FalconTracking Quest head getters - manual Posef conversion. Both new-account builds (WebGL 2022 + Android 2021.3) failed at Execute scripts on the same two errors: FalconTracking.cs(64,22)/(68,22) CS0029 - this SDK's OVRPlugin.Vector3f/Quatf have NO implicit conversion to Unity Vector3/Quaternion and OVRPlugin.cs ships no ToVector3/ToQuaternion helper (verified in the project's own file). Head getters now convert manually via ToUnity helpers (position x,y,-z; quaternion -x,-y,z,w - the standard handedness flip; bridge is inert on Quest, flip compile-verified only). Clone step PASSED on the new org - the private repo connection works.

ROUND 96 (2026-11-23): WebGL graphics API pinned to WebGL 2.0. WebGL build #3 (2021.3) compiled with ZERO errors, then the player build died instantly: "Error building Player: Incompatible color space with graphics API" -> export directory empty. Cause verified in ProjectSettings.asset: project color space is Linear (m_ActiveColorSpace: 1) and there was NO WebGLSupport entry in m_BuildTargetGraphicsAPIs at all (only iOS/Android/Windows) - the export never targeted WebGL, so it resolved to WebGL 1.0, which cannot do Linear. Fix: added WebGLSupport entry, m_APIs 0e000000 (OpenGLES3 = WebGL 2.0), m_Automatic 0. Per-platform list - the Android entry and the Quest build are untouched, color space stays Linear everywhere.

ROUND 97 (2026-11-23): WebGL API value corrected - round 96's 0e000000 (14) was the WRONG device type (it belongs to XboxOnePlayer's list, per GitHub code search of real ProjectSettings files). Real WebGL projects serialize WebGLSupport as m_APIs 0b000000 (WebGL 2.0 only) or 080000000b000000 (both). So the WebGL device types are 8 = WebGL 1.0 / OpenGLES2 and 11 = WebGL 2.0 / OpenGLES3 - which also matches this project's own Android list [11, 8] = GLES3 then GLES2. Round 96's entry gave the editor no valid WebGL API, so the color-space check failed identically. Now: WebGLSupport m_APIs 0b000000, Automatic 0 (WebGL 2.0 only, Linear-compatible per Unity docs).

ROUND 98 (2026-11-23): loader gray text SOLVED by Sans on device - Z-FIGHTING, not fog, not bloom. His chain: the panel is a slightly transparent black box; the red ACCESS DENIED text came out DARK RED, proving the dark translucent panel was blending over the text; tilting his head made the percent text appear/disappear (per-angle depth winner). Code confirms: all six TextMesh readouts sat at holder-local z 0.01 on a 0.005-scale canvas = 0.05 mm in front of the panel - effectively coplanar, depth precision swallows it at any distance (worse far away = "gray at distance, fine up close"). Fix: every readout z 0.01 -> 2.0 local (= 1 cm real separation, 200x). Rounds 88/92's material/atlas work was chasing the wrong cause; the bloom Sans kept flagging was a red herring of my own making - the separation was the bug all along.

ROUND 99 (2026-12-22): Apply FalconMod menu never existed. Sans opened the project on the Yoga (editor repaired, first real editor session) and the round-81 bake window had no menu. Editor.log says it outright: "Ignoring menu item Apply FalconMod because it is in no submenu!" - a bare top-level [MenuItem("Apply FalconMod")] is refused by Unity 2021.3; menu items must live in a submenu. The script compiled clean the whole time, so nothing ever flagged it (UBA builds don't care). Fix: [MenuItem("Apply FalconMod/Open")] - top-level "Apply FalconMod" menu, "Open" item opens the bake window. Same session: 372 console errors were one bug - AstarPath (A* DLL from the export, built against GT's Unity) ctor throws MissingMethodException (CustomSampler.Create(string) absent in 2021.3.45f2), then OnDrawGizmos NREs every Scene repaint. Gizmos off stops the spam; component itself still broken in-editor.

ROUND 100 (2026-12-22): FalconMeshCutWindow - cut holes in combined meshes via a CUTOBJ marker (Sans: "intercept obj name CUTOBJ"). The level is merged into combined meshes (forest = Uncover ForestCombined-mesh-mesh / Combined Mesh (root_scene) 99, visual-only, no collider), so a rock slab in the wall can't be selected or deleted alone. Tool: place a GameObject named CUTOBJ over the part to remove, scale to hole size, select the mesh object, Apply FalconMod > Cut Mesh (CUTOBJ) > Cut. Triangles whose center is inside CUTOBJ's world bounds are removed; result saves as a new asset under Assets/FalconMod/CutMeshes and is assigned (original untouched, undoable). Vertices/UVs/lightmap UVs preserved; only index buffers shrink. MeshCollider on the target gets the cut mesh too; otherwise collision covering the spot is a separate object and still blocks. Editor-only, same folder/menu as the bake window.

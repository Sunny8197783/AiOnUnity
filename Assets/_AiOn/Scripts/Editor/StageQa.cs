// StageQa: checks every catalogued staging shot (StageShots) of the level that is loaded, in play mode.
//   StageQa.Snap(folder, filter)            at once: each shot is put on the camera, rendered into a texture and saved as
//                                           <shot id>.png (and <shot id>.push.png for the end of its push); returns the report.
//   StageQa.Run(folder, filter, frames)     over frames: each shot's Needs are applied and the camera held for `frames`
//                                           frames first (doors swing, people pose, lights settle), then checked and saved.
//                                           Returns at once; poll StageQa.Running, read StageQa.LastReport or <folder>/stage-qa.txt.
//                                           If the camera cannot be rendered into a texture, the game view itself is
//                                           grabbed instead (the report says so; such a picture shows the UI too).
//   StageQa.Check(filter)                   the report only, no pictures.
//   StageQa.List()                          every catalogued shot of every level (also outside play mode).
// From MCP (execute_code) in play mode:  return AiOn.EditorTools.StageQa.Snap(@"C:\temp\shots");
// The report says for each shot: OK / WARN / FAIL / SKIP, the eye-to-target distance and lens, whether the eye is inside
// geometry (colliders within the lens's room, a layout solid, back faces all around), whether the target is hidden (the
// first collider or layout solid on the line, ignoring what stands at the target itself), and the eye's height above the
// floor. Pictures are the game camera's own render without the UI, with the rows under the two letterbox bars darkened
// (an amber line marks each bar's edge): a head under a bar shows. The choice plate is not drawn.
// The player's own body is left out of a picture unless the shot has ShowPlayer (as in a hold). A shot placed relative to
// "player" is checked from where the player stands now, and one relative to "actor:key" is skipped (actors exist only
// while their scene runs): look at those in the scene itself.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AiOn.Levels;
using AiOn.Story;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AiOn.EditorTools
{
    public static class StageQa
    {
        public const string ReportFile = "stage-qa.txt";

        /// <summary>A Run is in progress.</summary>
        public static bool Running { get; private set; }
        /// <summary>What Run is doing now ("3/12 dday.hall304"), or how the last one ended.</summary>
        public static string Status { get; private set; } = "idle";
        /// <summary>The last report (Snap, Check or a finished Run).</summary>
        public static string LastReport { get; private set; } = "";

        /// <summary>Temp/StageQa under the project.</summary>
        public static string DefaultFolder => Path.GetFullPath(Path.Combine("Temp", "StageQa"));

        [MenuItem("AiOn/QA/Stage Shots: Snap Current Level")]
        static void MenuSnap() => Debug.Log(Snap());

        [MenuItem("AiOn/QA/Stage Shots: Run Current Level (held frames)")]
        static void MenuRun() => Debug.Log(Run());

        [MenuItem("AiOn/QA/Stage Shots: List All")]
        static void MenuList() => Debug.Log(List());

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------ session

        sealed class Session
        {
            public UnityStoryHost Host;
            public UnityStageFx Fx;
            public Camera Cam;
            public string Level, Folder;
            public List<StageShot> Shots;
            public List<StageCheck.Box> Solids = new List<StageCheck.Box>();
            public int Width, Height;
            /// <summary>The player's third-person body (null when there is none).</summary>
            public GameObject Body;
        }

        sealed class Finding
        {
            public string Id, Verdict, Note, Picture;
            public readonly List<string> Lines = new List<string>();
            public StagePose Pose, End;
            public bool ShowPlayer;
        }

        /// <summary>Runs every static initialiser that holds a shot and returns the catalogue (all levels).</summary>
        static List<StageShot> Catalogue()
        {
            StageShots.ResetRuntime();
            StageShots.Discover(typeof(Stage).Assembly);
            return StageShots.All;
        }

        static string Open(string folder, string filter, bool pictures, int width, int height, out Session s)
        {
            s = null;
            if (!Application.isPlaying) return "StageQa: enter play mode and load the level first (shots are checked against the live level).";
            var host = UnityStoryHost.Instance;
            if (!host) return "StageQa: no UnityStoryHost (start from the Boot scene).";
            if (host.LevelId == null || host.Loading) return "StageQa: no level is up yet.";
            var cam = host.cameraRig ? host.cameraRig.cam : null;
            if (!cam) return "StageQa: the host has no camera.";
            var fx = UnityStageFx.For(host);
            if (!fx) return "StageQa: the stage effects could not be made.";
            if (fx.Holding) return "StageQa: a staged moment is on screen; let it end first.";
            Catalogue();
            var shots = StageShots.ForLevel(host.LevelId);
            if (!string.IsNullOrEmpty(filter)) shots = shots.Where(x => x.Id != null && x.Id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            s = new Session { Host = host, Fx = fx, Cam = cam, Level = host.LevelId, Shots = shots, Width = Mathf.Clamp(width, 320, 3840), Height = Mathf.Clamp(height, 180, 2160) };
            var body = host.player ? host.player.transform.Find("Body") : null;
            s.Body = body ? body.gameObject : null;
            if (pictures)
            {
                s.Folder = string.IsNullOrEmpty(folder) ? DefaultFolder : Path.GetFullPath(folder);
                try { Directory.CreateDirectory(s.Folder); }
                catch (Exception e) { s = null; return "StageQa: cannot make the folder: " + e.Message; }
            }
            var layout = host.LayoutOf(host.LevelId);
            if (layout)
                foreach (var b in layout.solids)
                    if (b != null && !b.IsEmpty && !host.MapSolidOff(b)) s.Solids.Add(new StageCheck.Box(b.x0, b.x1, b.y0, b.y1, b.z0, b.z1));
            return null;
        }

        // ------------------------------------------------------------------ entry points

        /// <summary>Every catalogued shot, by level. Works outside play mode (nothing is resolved).</summary>
        public static string List()
        {
            var all = Catalogue();
            var sb = new StringBuilder();
            sb.AppendLine($"StageQa: {all.Count} catalogued shots");
            foreach (var g in all.GroupBy(x => x.Level ?? "(any level)").OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                sb.AppendLine($"== {g.Key} ({g.Count()})");
                foreach (var shot in g) sb.AppendLine("   " + shot + (string.IsNullOrEmpty(shot.Note) ? "" : "   | " + shot.Note));
            }
            return LastReport = sb.ToString();
        }

        /// <summary>The report for the loaded level's shots, no pictures.</summary>
        public static string Check(string filter = null)
        {
            if (Running) return "StageQa: a Run is in progress (" + Status + ").";
            var err = Open(null, filter, false, 1280, 720, out var s);
            if (err != null) return LastReport = err;
            var found = new List<Finding>();
            foreach (var shot in s.Shots) found.Add(Evaluate(s, shot));
            return LastReport = Report(s, found, null);
        }

        /// <summary>
        /// At once: every shot of the loaded level rendered to &lt;folder&gt;/&lt;shot id&gt;.png and checked. Needs are applied
        /// for the render but nothing has frames to settle (a door stays where it is): use Run for shots that need them.
        /// </summary>
        public static string Snap(string folder = null, string filter = null, int width = 1280, int height = 720)
        {
            if (Running) return "StageQa: a Run is in progress (" + Status + ").";
            var err = Open(folder, filter, true, width, height, out var s);
            if (err != null) return LastReport = err;
            var found = new List<Finding>();
            foreach (var shot in s.Shots)
            {
                var keys = ApplyNeeds(s, shot);
                try
                {
                    Physics.SyncTransforms();
                    var f = Evaluate(s, shot);
                    Picture(s, f);
                    found.Add(f);
                }
                catch (Exception e) { found.Add(Failed(shot, e)); }
                finally { NeedsBack(s, keys); }
            }
            return LastReport = Report(s, found, "states were applied without frames to settle (StageQa.Run holds each shot first)");
        }

        // ---- Run: over frames ----

        static Session _s;
        static List<Finding> _found;
        static int _index, _since, _frames, _grabAt;
        static Finding _grabbing;
        static StageShot _shot;
        static StagePose _pose;
        static List<string> _keys;
        static bool _prevOverride;
        static Vector3 _prevPos, _prevTarget;
        static float _prevFov;

        /// <summary>
        /// Over frames: each shot's Needs are applied and the camera held for `frames` frames, then it is checked and saved.
        /// Returns at once with what was started; the report is in StageQa.LastReport and &lt;folder&gt;/stage-qa.txt when
        /// StageQa.Running is false again.
        /// </summary>
        public static string Run(string folder = null, string filter = null, int frames = 12, int width = 1280, int height = 720)
        {
            if (Running) return "StageQa: already running (" + Status + ").";
            var err = Open(folder, filter, true, width, height, out var s);
            if (err != null) return LastReport = err;
            if (s.Shots.Count == 0) return LastReport = Report(s, new List<Finding>(), null);
            _s = s; _found = new List<Finding>(); _index = -1; _frames = Mathf.Clamp(frames, 1, 600); _shot = null; _keys = null; _grabbing = null;
            var rig = s.Host.cameraRig;
            _prevOverride = rig.overrideActive; _prevPos = rig.overridePosition; _prevTarget = rig.overrideTarget; _prevFov = rig.overrideFov;
            Running = true;
            Advance();
            EditorApplication.update += Tick;
            return $"StageQa: started {s.Shots.Count} shots of '{s.Level}', {_frames} frames each, into {s.Folder}. Poll StageQa.Running; the report is StageQa.LastReport and {Path.Combine(s.Folder, ReportFile)}.";
        }

        /// <summary>Stops a Run now (what was checked so far is reported).</summary>
        public static string Stop()
        {
            if (!Running) return "StageQa: not running.";
            Finish("stopped");
            return LastReport;
        }

        static void Advance()
        {
            NeedsBack(_s, _keys); _keys = null;
            while (true)
            {
                _index++;
                if (_index >= _s.Shots.Count) { _shot = null; return; }
                var shot = _s.Shots[_index];
                var keys = ApplyNeeds(_s, shot);
                if (StageMath.TryPose(shot, _s.Fx.Find, out var pose, out _))
                {
                    _shot = shot; _pose = pose; _keys = keys; _since = Time.frameCount;
                    Status = $"{_index + 1}/{_s.Shots.Count} {shot.Id}";
                    return;
                }
                NeedsBack(_s, keys);
                _found.Add(Evaluate(_s, shot)); // SKIP with its reason
            }
        }

        static void Tick()
        {
            try
            {
                if (!Application.isPlaying || _s == null || !_s.Host || _s.Host.LevelId != _s.Level || _s.Host.Loading || !_s.Cam) { Finish("stopped: play mode or the level ended"); return; }
                if (_shot == null) { Finish(null); return; }
                var rig = _s.Host.cameraRig;
                if (!rig) { Finish("stopped: the camera rig is gone"); return; }
                if (_s.Fx.Holding) { Finish("stopped: a staged moment started"); return; }
                rig.overrideActive = true;
                rig.overridePosition = UnityStageFx_ToUnity(_pose.Eye);
                rig.overrideTarget = UnityStageFx_ToUnity(_pose.Target);
                rig.overrideFov = (float)_pose.Fov;
                if (Time.frameCount - _since < _frames) return;
                if (_grabbing != null)
                {
                    // the game view was grabbed for this shot: the file is written at the end of the frame it was asked in
                    if (Time.frameCount - _grabAt < 3) return;
                    _found.Add(_grabbing); _grabbing = null;
                    Advance();
                    return;
                }
                Finding f;
                try { f = Evaluate(_s, _shot); Picture(_s, f); }
                catch (Exception e) { f = Failed(_shot, e); }
                if (f.Pose != null && _s.Folder != null && (f.Picture == null || f.Picture.Contains(BlackMark)))
                {
                    // the camera could not be rendered into a texture, or came out black: the held shot is on screen
                    // (the rig has held it for these frames), so the game view is taken as well
                    string file = FileOf(f.Id) + ".view.png";
                    try
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(_s.Folder, file));
                        f.Picture = (f.Picture != null ? f.Picture + ", " : "") + file + " (the game view, with the UI)";
                        _grabbing = f; _grabAt = Time.frameCount;
                        return;
                    }
                    catch (Exception e) { f.Lines.Add("no game view picture: " + e.Message); }
                }
                _found.Add(f);
                Advance();
            }
            catch (Exception e) { Debug.LogException(e); Finish("failed: " + e.Message); }
        }

        static void Finish(string problem)
        {
            EditorApplication.update -= Tick;
            var s = _s;
            try
            {
                if (s != null)
                {
                    NeedsBack(s, _keys);
                    var rig = s.Host ? s.Host.cameraRig : null;
                    if (rig)
                    {
                        if (_prevOverride) { rig.overrideActive = true; rig.overridePosition = _prevPos; rig.overrideTarget = _prevTarget; rig.overrideFov = _prevFov; }
                        else rig.overrideActive = false;
                    }
                }
            }
            catch (Exception e) { Debug.LogException(e); }
            Running = false;
            Status = problem ?? "done";
            if (_grabbing != null && _found != null) _found.Add(_grabbing);
            LastReport = s != null ? Report(s, _found ?? new List<Finding>(), problem) : "StageQa: " + Status;
            _s = null; _found = null; _shot = null; _keys = null; _grabbing = null;
            Debug.Log(LastReport);
        }

        // ------------------------------------------------------------------ one shot

        static Vector3 UnityStageFx_ToUnity(double[] p) => LevelLayout.ToUnity((float)p[0], (float)p[1], (float)p[2]);

        static List<string> ApplyNeeds(Session s, StageShot shot)
        {
            var keys = new List<string>();
            if (shot.Needs == null) return keys;
            foreach (var kv in shot.Needs)
            {
                if (kv.Key == null || kv.Value == null) continue;
                try { s.Fx.State(kv.Key, kv.Value); keys.Add(kv.Key); }
                catch (Exception e) { Debug.LogWarning($"[StageQa] {shot.Id}: state {kv.Key} failed: {e.Message}"); }
            }
            return keys;
        }

        static void NeedsBack(Session s, List<string> keys)
        {
            if (s == null || keys == null || !s.Fx) return;
            foreach (var k in keys)
            {
                try { s.Fx.State(k, null); } catch (Exception e) { Debug.LogException(e); }
            }
        }

        static Finding Failed(StageShot shot, Exception e)
        {
            var f = new Finding { Id = shot.Id, Verdict = "FAIL", Note = shot.Note };
            f.Lines.Add("the check threw: " + e.GetType().Name + ": " + e.Message);
            return f;
        }

        static readonly Vector3[] Six = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

        static bool Ignored(Session s, Collider c)
        {
            if (!c) return true;
            var player = s.Host.player;
            if (player && c.transform.IsChildOf(player.transform)) return true;
            // people are subjects, not walls; an animated door or lift is still a wall
            return UnityStageFx.IsPerson(c.transform);
        }

        static string PathOf(Collider c)
        {
            var t = c.transform;
            return t.parent ? t.parent.name + "/" + t.name : t.name;
        }

        static string V(double[] p) => string.Format(Inv, "({0:0.00}, {1:0.00}, {2:0.00})", p[0], p[1], p[2]);

        static Finding Evaluate(Session s, StageShot shot)
        {
            var f = new Finding { Id = shot.Id, Note = shot.Note, ShowPlayer = shot.ShowPlayer };
            if (!StageMath.TryPose(shot, s.Fx.Find, out var pose, out var why))
            {
                f.Verdict = "SKIP";
                f.Lines.Add(why + (why != null && why.Contains("actor:") ? " (actors are staged at run time: check this shot in the scene)" : ""));
                return f;
            }
            f.Pose = pose;
            if (shot.Eye?.Id == "player" || shot.Target?.Id == "player") f.Lines.Add("placed relative to the player: checked from where the player stands now");
            if (shot.Push != null) f.End = StageMath.PoseAt(new StageCam { Id = shot.Id, Base = pose, Push = shot.Push, Settled = true }, 0, true);
            double dist = StageMath.Distance(pose.Eye, pose.Target);
            f.Lines.Add(string.Format(Inv, "distance {0:0.00} m, fov {1:0.#}, eye {2} -> target {3}", dist, pose.Fov, V(pose.Eye), V(pose.Target)));
            bool inside = false, hidden = false, cramped = false, noFloor = false;
            Look(s, pose, "", f, ref inside, ref hidden, ref cramped, ref noFloor);
            if (f.End != null) Look(s, f.End, "after the push: ", f, ref inside, ref hidden, ref cramped, ref noFloor);
            bool odd = StageCheck.OddLens(pose.Fov, dist);
            if (odd) f.Lines.Add("lens or distance looks like a typo (fov 15..75, distance 0.6..60 m expected)");
            f.Verdict = StageCheck.Verdict(true, inside, hidden, cramped, odd, noFloor);
            return f;
        }

        static void Look(Session s, StagePose pose, string label, Finding f, ref bool inside, ref bool hidden, ref bool cramped, ref bool noFloor)
        {
            Vector3 eye = UnityStageFx_ToUnity(pose.Eye), target = UnityStageFx_ToUnity(pose.Target);
            double dist = StageMath.Distance(pose.Eye, pose.Target);
            const int mask = Physics.DefaultRaycastLayers;

            // ---- the eye: colliders within the lens's room, layout solids, back faces all around ----
            var touching = Physics.OverlapSphere(eye, (float)StageCheck.LensRoom, mask, QueryTriggerInteraction.Ignore).Where(c => !Ignored(s, c)).Select(PathOf).Distinct().ToList();
            if (touching.Count > 0) { inside = true; f.Lines.Add(label + "eye INSIDE geometry: " + string.Join(", ", touching.Take(4))); }
            else
            {
                var near = Physics.OverlapSphere(eye, 0.3f, mask, QueryTriggerInteraction.Ignore).Where(c => !Ignored(s, c)).Select(PathOf).Distinct().ToList();
                if (near.Count > 0) { cramped = true; f.Lines.Add(label + "eye within 0.3 m of: " + string.Join(", ", near.Take(4))); }
            }
            foreach (var b in s.Solids)
                if (StageCheck.Inside(pose.Eye, b))
                {
                    inside = true;
                    f.Lines.Add(string.Format(Inv, "{0}eye INSIDE a layout solid x {1:0.##}..{2:0.##}, y {3:0.##}..{4:0.##}, z {5:0.##}..{6:0.##}", label, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1));
                    break;
                }
            bool wasBack = Physics.queriesHitBackfaces;
            try
            {
                Physics.queriesHitBackfaces = true;
                int back = 0;
                foreach (var d in Six)
                    if (Physics.Raycast(eye, d, out var h, 40f, mask, QueryTriggerInteraction.Ignore) && !Ignored(s, h.collider) && Vector3.Dot(h.normal, d) > 0.05f) back++;
                if (back >= 4) { inside = true; f.Lines.Add($"{label}eye INSIDE a mesh (back faces on {back} of 6 sides)"); }
                else if (back >= 2) { cramped = true; f.Lines.Add($"{label}eye may be behind a mesh (back faces on {back} of 6 sides)"); }
            }
            finally { Physics.queriesHitBackfaces = wasBack; }

            // ---- the line to the target ----
            var dir = target - eye;
            float len = dir.magnitude;
            if (len > 1e-3f)
            {
                var hits = Physics.RaycastAll(eye, dir / len, len, mask, QueryTriggerInteraction.Ignore);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits)
                {
                    if (Ignored(s, h.collider)) continue;
                    if (len - h.distance <= (float)StageCheck.SubjectRoom) break; // what the subject stands on or against
                    hidden = true;
                    f.Lines.Add(string.Format(Inv, "{0}target HIDDEN at {1:0.00} of {2:0.00} m by {3}", label, h.distance, len, PathOf(h.collider)));
                    break;
                }
            }
            foreach (var b in s.Solids)
            {
                var e = StageCheck.Enters(pose.Eye, pose.Target, b);
                if (!StageCheck.Blocks(e, dist)) continue;
                hidden = true;
                f.Lines.Add(string.Format(Inv, "{0}target HIDDEN at {1:0.00} of {2:0.00} m by a layout solid x {3:0.##}..{4:0.##}, y {5:0.##}..{6:0.##}, z {7:0.##}..{8:0.##}",
                    label, e.Value * dist, dist, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1));
                break;
            }

            // ---- the floor under the eye ----
            if (Physics.Raycast(eye, Vector3.down, out var floor, 8f, mask, QueryTriggerInteraction.Ignore))
                f.Lines.Add(string.Format(Inv, "{0}eye {1:0.00} m above {2}", label, floor.distance, PathOf(floor.collider)));
            else { noFloor = true; f.Lines.Add(label + "no floor within 8 m under the eye"); }
        }

        // ------------------------------------------------------------------ pictures

        static string FileOf(string id)
        {
            var sb = new StringBuilder(id ?? "shot");
            foreach (var c in Path.GetInvalidFileNameChars()) sb.Replace(c, '_');
            return sb.ToString();
        }

        static void Picture(Session s, Finding f)
        {
            if (s.Folder == null || f.Pose == null) return;
            string name = FileOf(f.Id);
            f.Picture = Render(s, f.Pose, Path.Combine(s.Folder, name + ".png"), !f.ShowPlayer);
            if (f.End != null)
            {
                var end = Render(s, f.End, Path.Combine(s.Folder, name + ".push.png"), !f.ShowPlayer);
                if (end != null) f.Picture += ", " + end;
            }
        }

        /// <summary>The game camera at a pose, rendered into a texture now and saved; the camera is left as it was.</summary>
        static string Render(Session s, StagePose pose, string path, bool hideBody)
        {
            var cam = s.Cam;
            var t = cam.transform;
            var pos = t.position; var rot = t.rotation; float fov = cam.fieldOfView; var prevTarget = cam.targetTexture; var prevActive = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(s.Width, s.Height, 24, RenderTextureFormat.ARGB32);
            Texture2D tex = null;
            bool bodyWas = s.Body && s.Body.activeSelf;
            try
            {
                if (hideBody && bodyWas) s.Body.SetActive(false);
                Vector3 eye = UnityStageFx_ToUnity(pose.Eye), target = UnityStageFx_ToUnity(pose.Target);
                t.SetPositionAndRotation(eye, Quaternion.LookRotation((target - eye).normalized, Vector3.up));
                cam.fieldOfView = (float)pose.Fov;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(s.Width, s.Height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, s.Width, s.Height), 0, 0);
                tex.Apply();
                bool black = AllBlack(tex);
                Bars(tex);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                return Path.GetFileName(path) + (black ? " (" + BlackMark + ": an unlit place, or the camera did not render)" : "");
            }
            catch (Exception e)
            {
                f_lastRenderError = e.Message;
                Debug.LogWarning("[StageQa] render failed for " + path + ": " + e.Message);
                return null;
            }
            finally
            {
                if (hideBody && bodyWas && s.Body) s.Body.SetActive(true);
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                cam.fieldOfView = fov;
                t.SetPositionAndRotation(pos, rot);
                RenderTexture.ReleaseTemporary(rt);
                if (tex) Object.DestroyImmediate(tex);
            }
        }

        /// <summary>
        /// The letterbox as the player sees it: the rows under the two bars darkened, with a line at each bar's edge, so a
        /// head framed under a bar shows in the picture (the darkened part is still readable).
        /// </summary>
        static void Bars(Texture2D tex)
        {
            int rows = StageCheck.BarRows(tex.height, UnityStageFx.Bar);
            if (rows <= 0) return;
            var px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            var edge = new Color32(255, 196, 64, 255);
            for (int y = 0; y < h; y++)
            {
                bool under = y < rows || y >= h - rows;
                bool line = y == rows || y == rows - 1 || y == h - rows || y == h - rows - 1;
                if (!under && !line) continue;
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (line) { px[i] = edge; continue; }
                    var c = px[i];
                    px[i] = new Color32((byte)(c.r / 4), (byte)(c.g / 4), (byte)(c.b / 4), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
        }

        static string f_lastRenderError;
        const string BlackMark = "ALL BLACK";

        /// <summary>A grid of samples is black everywhere: nothing was lit, or nothing was drawn.</summary>
        static bool AllBlack(Texture2D tex)
        {
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 12; x++)
                {
                    var c = tex.GetPixel((int)((x + 0.5f) / 12f * tex.width), (int)((y + 0.5f) / 8f * tex.height));
                    if (c.r > 0.012f || c.g > 0.012f || c.b > 0.012f) return false;
                }
            return true;
        }

        // ------------------------------------------------------------------ report

        static string Report(Session s, List<Finding> found, string remark)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"StageQa  level={s.Level}  shots={s.Shots.Count}  checked={found.Count}{(s.Folder != null ? "  folder=" + s.Folder : "")}");
            if (!string.IsNullOrEmpty(remark)) sb.AppendLine("note: " + remark);
            if (s.Folder != null) sb.AppendLine($"pictures: the top and bottom {StageCheck.BarRows(s.Height, UnityStageFx.Bar)} rows are under the letterbox in play (darkened, amber edge)");
            if (s.Shots.Count == 0) sb.AppendLine("no catalogued shot for this level (StageShots.Register, or a static StageShot field, with Level = \"" + s.Level + "\")");
            foreach (var f in found)
            {
                sb.AppendLine($"[{f.Verdict,-4}] {f.Id}{(f.Picture != null ? "   -> " + f.Picture : "")}");
                if (!string.IsNullOrEmpty(f.Note)) sb.AppendLine("       should show: " + f.Note);
                foreach (var line in f.Lines) sb.AppendLine("       " + line);
            }
            int ok = found.Count(x => x.Verdict == "OK"), warn = found.Count(x => x.Verdict == "WARN"), fail = found.Count(x => x.Verdict == "FAIL"), skip = found.Count(x => x.Verdict == "SKIP");
            sb.AppendLine($"summary: {ok} ok, {warn} warn, {fail} fail, {skip} skipped");
            if (f_lastRenderError != null) { sb.AppendLine("a render failed: " + f_lastRenderError); f_lastRenderError = null; }
            var text = sb.ToString();
            if (s.Folder != null)
            {
                try { File.WriteAllText(Path.Combine(s.Folder, ReportFile), text, new UTF8Encoding(false)); }
                catch (Exception e) { Debug.LogWarning("[StageQa] report not written: " + e.Message); }
            }
            return text;
        }
    }
}

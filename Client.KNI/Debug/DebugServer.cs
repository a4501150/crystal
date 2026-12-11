using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirObjects;
using Client.MirScenes;
using Client.MirScenes.Dialogs;
using Client.MirUi;
using SlimDX;

namespace Client.Debug
{
    // Debug-only control bridge (DEBUG builds with DebugMode=True).
    // Exposes the live control tree over HTTP so automated tests can read the
    // UI, click buttons and fill text boxes deterministically. Actions are
    // marshalled onto the game thread through TickQueue.
    public static class DebugServer
    {
        public static readonly ConcurrentQueue<Action> TickQueue = new ConcurrentQueue<Action>();

        static readonly Dictionary<string, MirControl> _ids = new Dictionary<string, MirControl>();
        static readonly Dictionary<string, MirControl> _paths = new Dictionary<string, MirControl>();
        static TcpListener _listener;

        public static void Start(int port)
        {
            _listener = new TcpListener(System.Net.IPAddress.Loopback, port);
            _listener.Start();
            var thread = new System.Threading.Thread(AcceptLoop) { IsBackground = true, Name = "DebugBridge" };
            thread.Start();
            Console.WriteLine($"[DebugBridge] listening on http://127.0.0.1:{port}");
        }

        static void AcceptLoop()
        {
            while (true)
            {
                TcpClient client;
                try { client = _listener.AcceptTcpClient(); }
                catch { return; }
                var t = new System.Threading.Thread(() => Serve(client)) { IsBackground = true };
                t.Start();
            }
        }

        static void Serve(TcpClient client)
        {
            try
            {
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;
                using (client)
                using (var stream = client.GetStream())
                {
                    if (!ReadHttpRequest(stream, out string method, out string path, out string body))
                        return;

                    object response;
                    string responseType = null;
                    switch (method + " " + path.Split('?')[0])
                    {
                        case "GET /tree":
                            response = BuildTree();
                            break;
                        case "GET /state":
                            response = BuildState();
                            break;
                        case "GET /player":
                            response = BuildPlayer();
                            break;
                        case "GET /nearby":
                            response = BuildNearby(path);
                            break;
                        case "GET /targets":
                            response = BuildTargets();
                            break;
                        case "GET /nav":
                            response = BuildNav();
                            break;
                        case "GET /corpses":
                            response = BuildCorpses();
                            break;
                        case "GET /portals":
                            response = BuildPortals(path);
                            break;
                        case "GET /loot":
                            response = BuildLootState();
                            break;
                        case "GET /quests":
                            response = BuildQuests(path);
                            break;
                        case "POST /key":
                            response = HandleKey(path);
                            break;
                        case "GET /ui/shot":
                            response = HandleUiShot(path);
                            break;
                        case "GET /ui/preview":
                            response = HandleUiPreview(path);
                            break;
                        case "GET /ui":
                            response = BuildUiPage();
                            responseType = "html";
                            break;
                        case "GET /ui/components":
                            response = BuildComponentsPage();
                            responseType = "html";
                            break;
                        case "GET /ui/preset":
                            response = HandleUiPreset(path);
                            break;
                        case "GET /ui/data":
                            response = HandleUiDataGet(path);
                            break;
                        case "POST /ui/data":
                            response = HandleUiDataPost(path, body);
                            break;
                        case "POST /language":
                            response = HandleLanguage(path);
                            break;
                        case "POST /lock":
                            response = HandleLock(path);
                            break;
                        case "POST /autopath":
                            response = HandleAutoPath(path);
                            break;
                        case "POST /target":
                            response = HandleTarget(path);
                            break;
                        case "POST /rt":
                            response = HandleRt(path);
                            break;
                        case "POST /walk":
                            response = HandleWalk(path);
                            break;
                        case "POST /logout":
                            TickQueue.Enqueue(() =>
                            {
                                try { GameScene.Scene.LogOut(); }
                                catch (Exception ex) { Console.WriteLine("[DebugBridge] logout error: " + ex.Message); }
                            });
                            response = "queued logout";
                            break;
                        case "POST /click":
                            response = HandleClick(path);
                            break;
                        case "POST /text":
                            response = HandleText(path, body);
                            break;
                        case "POST /chat":
                            response = HandleChat(body);
                            break;
                        case "POST /focus":
                            response = HandleFocus(path);
                            break;
                        case "POST /move":
                            response = HandleMove(path);
                            break;
                        default:
                            response = "404 not found";
                            break;
                    }

                    byte[] payload;
                    string contentType = "text/plain; charset=utf-8";
                    if (response is byte[] bin)
                    {
                        payload = bin;
                        contentType = "image/png";
                    }
                    else
                    {
                        payload = Encoding.UTF8.GetBytes((string)response);
                        if (responseType == "html") contentType = "text/html; charset=utf-8";
                    }
                    var headers = Encoding.UTF8.GetBytes(
                        "HTTP/1.1 200 OK\r\nContent-Type: " + contentType + "\r\n" +
                        $"Content-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                    stream.Write(headers, 0, headers.Length);
                    stream.Write(payload, 0, payload.Length);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[DebugBridge] serve error: " + ex.Message);
            }
        }

        // Per-connection, byte-exact HTTP/1.1 parser (thread-safe, full UTF-8 body support).
        static bool ReadHttpRequest(NetworkStream stream, out string method, out string path, out string body)
        {
            method = string.Empty;
            path = string.Empty;
            body = string.Empty;

            using var raw = new MemoryStream();
            var buf = new byte[4096];
            int headerEnd = -1;

            while (headerEnd < 0 && raw.Length < 65536)
            {
                int n = stream.Read(buf, 0, buf.Length);
                if (n <= 0) return false;
                raw.Write(buf, 0, n);
                byte[] bytes = raw.GetBuffer();
                int len = (int)raw.Length;
                for (int i = 0; i <= len - 4; i++)
                {
                    if (bytes[i] == '\r' && bytes[i + 1] == '\n' && bytes[i + 2] == '\r' && bytes[i + 3] == '\n')
                    {
                        headerEnd = i;
                        break;
                    }
                }
            }

            if (headerEnd < 0) return false;

            string headerText = Encoding.ASCII.GetString(raw.GetBuffer(), 0, headerEnd);
            string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0) return false;
            string[] first = lines[0].Trim().Split(' ');
            if (first.Length < 2) return false;

            method = first[0];
            path = first[1];

            int contentLength = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0 && lines[i].Substring(0, colon).Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    int.TryParse(lines[i].Substring(colon + 1).Trim(), out contentLength);
            }

            int bodyOffset = headerEnd + 4;
            int haveBody = (int)raw.Length - bodyOffset;
            if (contentLength > 0 && contentLength <= 1024 * 1024)
            {
                while (haveBody < contentLength)
                {
                    int n = stream.Read(buf, 0, Math.Min(buf.Length, contentLength - haveBody));
                    if (n <= 0) break;
                    raw.Write(buf, 0, n);
                    haveBody += n;
                }
                body = Encoding.UTF8.GetString(raw.GetBuffer(), bodyOffset, Math.Min(haveBody, contentLength));
            }
            else if (haveBody > 0)
            {
                body = Encoding.UTF8.GetString(raw.GetBuffer(), bodyOffset, haveBody);
            }

            return true;
        }

        static string BuildTree()
        {
            // control access must happen on the game thread
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = null;
            TickQueue.Enqueue(() =>
            {
                try { result = BuildTreeGame(); }
                finally { done.Set(); }
            });
            done.Wait(3000);
            return result ?? "tree timeout (game thread busy)";
        }

        static string BuildTreeGame()
        {
            var sb = new StringBuilder();
            lock (_ids)
            {
                _ids.Clear();
                _paths.Clear();
            }
            int counter = 0;
            var scene = MirScene.ActiveScene;
            if (scene == null) return "no active scene";
            Walk(scene, Point.Empty, scene.GetType().Name, sb, ref counter);
            return sb.ToString();
        }

        static void Walk(MirControl control, Point offset, string path, StringBuilder sb, ref int counter)
        {
            counter++;
            string id = "e" + counter;
            lock (_ids) { _ids[id] = control; }
            lock (_paths) { _paths[path] = control; }

            var abs = new Point(offset.X + control.Location.X, offset.Y + control.Location.Y);
            string text = "";
            if (control is MirLabel label) text = " text=" + Quote(label.Text ?? "");
            else if (control is MirRichTextLine rich)
            {
                text = " text=" + Quote(rich.PlainText ?? "");
                var links = rich.GetInteractiveSpans();
                if (links.Count > 0)
                    text += " links=[" + string.Join(",", links.Select(l => $"{l.Index}:{Quote(l.Text)}@({l.Bounds.X},{l.Bounds.Width})")) + "]";
            }
            else if (control is MirTextBox box) text = " text=" + Quote(box.Text ?? "") + (box.TextBox.Focused ? " FOCUSED" : "");
            else if (control is Client.MirUi.MirSkinInput sinp) text = " text=" + Quote(sinp.Text ?? "") + (sinp.InnerTextBox.TextBox.Focused ? " FOCUSED" : "");
            else if (control is Client.MirUi.MirSkinButton sbtn) text = " text=" + Quote(sbtn.Text ?? "") + (sbtn.Selected ? " SELECTED" : "") + (sbtn.Active ? " ACTIVE" : "");
            else if (control is Client.MirUi.MirSkinCheckBox schk) text = " text=" + Quote(schk.Text ?? "") + (schk.Checked ? " CHECKED" : " UNCHECKED");

            string extra = "";
            if (control is MirImageControl image) extra = $" index={image.Index}";
            if ((control is MirButton || control is Client.MirUi.MirSkinButton || control is Client.MirUi.MirSkinCheckBox) && !control.Enabled) extra += " DISABLED";

            sb.AppendLine($"{id} {path} loc=({abs.X},{abs.Y}) size={control.Size.Width}x{control.Size.Height}" +
                          $"{(control.Visible ? "" : " HIDDEN")}{extra}{text}");

            var counts = new Dictionary<string, int>();
            foreach (MirControl child in control.Controls)
            {
                string typeName = child.GetType().Name;
                counts.TryGetValue(typeName, out int ordinal);
                counts[typeName] = ordinal + 1;
                Walk(child, abs, $"{path}/{typeName}[{ordinal}]", sb, ref counter);
            }
        }

        static MirControl Resolve(string path, string id)
        {
            if (!string.IsNullOrEmpty(path))
            {
                lock (_paths) { _paths.TryGetValue(path, out var c); return c; }
            }
            lock (_ids) { _ids.TryGetValue(id, out var c); return c; }
        }

        static string Quote(string s) => "\"" + s.Replace("\"", "'") + "\"";

        static string BuildState()
        {
            var scene = MirScene.ActiveScene;
            var mo = Client.MirObjects.MapObject.MouseObject;
            var mc = MirControl.MouseControl;
            return $"scene={(scene == null ? "none" : scene.GetType().Name)} " +
                   $"uiScale={Settings.ActiveUiScale:0.00} " +
                   $"mouse=({CMain.MPoint.X},{CMain.MPoint.Y}) " +
                   $"over={(mo == null ? "none" : mo.Name)} " +
                   $"ctrl={(mc == null ? "none" : mc.GetType().Name + (string.IsNullOrEmpty(mc.Hint) ? "" : " hint=\"" + mc.Hint + "\""))} " +
                   $"frontmost={CMain.Time}";
        }

        static string BuildPlayer()
        {
            if (GameScene.User == null) return "no player";
            var user = GameScene.User;
            return $"name={user.Name} loc=({user.CurrentLocation.X},{user.CurrentLocation.Y})";
        }

        // Objects near the player: id name loc dist (monsters and players).
        static string BuildNearby(string path = null)
        {
            int radius = 12;
            var rStr = GetQuery(path, "r");
            if (!string.IsNullOrEmpty(rStr)) int.TryParse(rStr, out radius);
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = null;
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var user = GameScene.User;
                    if (user == null) { result = "no player"; return; }
                    var sb = new StringBuilder();
                    foreach (var ob in MapControl.Objects.Values)
                    {
                        if (ob == user || ob.Dead || !(ob is MonsterObject || ob is PlayerObject || ob is NPCObject || ob is ItemObject)) continue;
                        int dx = ob.CurrentLocation.X - user.CurrentLocation.X;
                        int dy = ob.CurrentLocation.Y - user.CurrentLocation.Y;
                        int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        if (dist > radius) continue;
                        string name = ob.Name ?? "";
                        int cut = name.IndexOf('(');
                        if (cut > 0) name = name.Substring(0, cut).TrimEnd();
                        sb.AppendLine($"id={ob.ObjectID} name={name} loc=({ob.CurrentLocation.X},{ob.CurrentLocation.Y}) dist={dist} rect={ob.DisplayRectangle} draw={ob.FinalDrawLocation} frame={(ob as NPCObject)?.DrawFrame.ToString() ?? "-"}");
                    }
                    result = sb.Length == 0 ? "nothing nearby" : sb.ToString().TrimEnd();
                }
                catch (Exception ex)
                {
                    result = "error: " + ex.Message;
                }
                finally { done.Set(); }
            });
            done.Wait(3000);
            return result ?? "nearby timeout";
        }

        // Target the nearest (or named) monster so the game's own auto-attack
        // walks into range and swings — the same path a real mouse click uses.
        // Dump a render target to PNG for diagnosing rendering issues:
        // /rt?which=floor|light|control[&file=path]
        static string HandleRt(string path)
        {
            string which = GetQuery(path, "which") ?? "floor";
            string file = GetQuery(path, "file") ?? $"rt_{which}.png";
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "timeout";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    Microsoft.Xna.Framework.Graphics.Texture2D tex = which switch
                    {
                        "floor" => DXManager.FloorTexture?.XnaTexture,
                        "light" => DXManager.LightTexture?.XnaTexture,
                        _ => null,
                    };
                    if (which == "input")
                    {
                        var map = GameScene.Scene?.MapControl;
                        var user = GameScene.User;
                        if (map == null || user == null) { result = "no map/user"; return; }
                        var t = MapObject.TargetObject;
                        result = $"time={CMain.Time} inputDelay={MapControl.InputDelay} " +
                                 $"target={(t == null ? "null" : t.Name + "@" + t.CurrentLocation + (t.Dead ? " DEAD" : ""))} " +
                                 $"hp={user.HP} mp={user.MP} dead={user.Dead} " +
                                 $"autoPath={map.AutoPath} path={(map.CurrentPath == null ? 0 : map.CurrentPath.Count)} " +
                                 $"nextAction={MapControl.NextAction} attackTime={GameScene.AttackTime} " +
                                 $"action={user.CurrentAction} queued={(user.QueuedAction != null ? user.QueuedAction.Action.ToString() : "none")}";
                        return;
                    }
                    if (which == "scene" || which == "maprt")
                    {
                        object owner = which == "scene" ? (object)MirScene.ActiveScene : GameScene.Scene.MapControl;
                        var f = owner.GetType().GetField("ControlTexture", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                        var t = f?.GetValue(owner) as SlimDX.Direct3D9.Texture;
                        if (t == null)
                        {
                            result = $"no ControlTexture on {owner.GetType().Name} (field={(f == null ? "missing" : "found")})";
                            return;
                        }
                        tex = t?.XnaTexture;
                    }
                    if (which == "reflect")
                    {
                        var t = Program.Form.Window.GetType();
                        var sb2 = new StringBuilder();
                        foreach (var p in t.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                            sb2.AppendLine($"P {p.PropertyType.Name} {p.Name}");
                        foreach (var f2 in t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                            sb2.AppendLine($"F {f2.FieldType.Name} {f2.Name}");
                        result = sb2.ToString().TrimEnd();
                        return;
                    }
                    if (which == "rtalpha")
                    {
                        var sb3 = new StringBuilder();
                        foreach (var (label, rt) in new[] {
                            ("scene", MirScene.ActiveScene), ("map", (object)GameScene.Scene.MapControl) })
                        {
                            var f3 = rt.GetType().GetField("ControlTexture", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            var t3 = (f3?.GetValue(rt) as SlimDX.Direct3D9.Texture)?.XnaTexture as Microsoft.Xna.Framework.Graphics.RenderTarget2D;
                            if (t3 == null) { sb3.AppendLine(label + ": none"); continue; }
                            var px = new Microsoft.Xna.Framework.Color[4];
                            t3.GetData(0, new Microsoft.Xna.Framework.Rectangle(5, 5, 2, 2), px, 0, 4);
                            sb3.AppendLine($"{label}: {px[0].R},{px[0].G},{px[0].B},{px[0].A} {px[1].R},{px[1].G},{px[1].B},{px[1].A}");
                        }
                        result = sb3.ToString().TrimEnd() +
                                 $" sceneBack={MirScene.ActiveScene.BackColour} sceneValid={MirScene.ActiveScene.TextureValid}";
                        return;
                    }
                    if (which == "textprobe")
                    {
                        var fnt = new System.Drawing.Font("Arial", 8F);
                        var custom = System.Uri.UnescapeDataString(GetQuery(path, "text") ?? "");
                        if (!string.IsNullOrEmpty(custom))
                        {
                            var sb5 = new StringBuilder();
                            var natural = System.Drawing.TextRenderer.MeasureText(custom, fnt);
                            var wrapped = System.Drawing.TextRenderer.MeasureText(CMain.Graphics, custom, fnt, new System.Drawing.Size(natural.Width + 3, int.MaxValue), System.Drawing.TextFormatFlags.WordBreak);
                            var ink = System.Drawing.TextRenderer.RenderInkBounds(custom, fnt);
                            sb5.AppendLine($"text='{custom}'");
                            sb5.AppendLine($"natural {natural.Width}x{natural.Height}  wrapped@{natural.Width + 3} {wrapped.Width}x{wrapped.Height}  ink {ink.Width}x{ink.Height}@{ink.X},{ink.Y}");
                            result = sb5.ToString().TrimEnd();
                            return;
                        }
                        var sb4 = new StringBuilder();
                        foreach (var s in new[] { "Sell", "Sell ", "Sell M", "Close", "H", "SellH", "物品栏（F9）", "物品栏", "（F9）", "（", " WWW" })
                        {
                            var sz = System.Drawing.TextRenderer.MeasureText(s, fnt);
                            var ink = System.Drawing.TextRenderer.RenderInkBounds(s, fnt);
                            sb4.AppendLine($"'{s}' -> measure {sz.Width}x{sz.Height} ink {ink.Width}x{ink.Height}@{ink.X},{ink.Y}");
                        }
                        result = sb4.ToString().TrimEnd();
                        return;
                    }
                    if (which == "mouseat")
                    {
                        // runs inside the outer TickQueue action — do NOT enqueue
                        // again here, a nested action would deadlock the queue
                        int cx = ParseInt(GetQuery(path, "x"), -1);
                        int cy = ParseInt(GetQuery(path, "y"), -1);
                        if (cx < 0 || cy < 0) { result = "need x,y"; return; }
                        CMain.MPoint = new Point(cx, cy);
                        MapControl.MouseLocation = new Point(cx, cy);
                        // refresh control hover exactly like a real cursor move,
                        // so MouseControl (and hints) reflect the synthetic point
                        var mv = new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.None, 0, cx, cy, 0);
                        MirScene.ActiveScene?.OnMouseMove(mv);
                        GameScene.Scene?.MapControl?.UpdateMouseObject();
                        var mo = Client.MirObjects.MapObject.MouseObject;
                        result = mo == null ? "none" : $"{mo.Name} id={mo.ObjectID} draw={mo.FinalDrawLocation} frame={(mo as Client.MirObjects.NPCObject)?.DrawFrame.ToString() ?? "-"}";
                        return;
                    }
                    if (which == "clickat")
                    {
                        int cx = ParseInt(GetQuery(path, "x"), -1);
                        int cy = ParseInt(GetQuery(path, "y"), -1);
                        if (cx < 0 || cy < 0) { result = "need x,y"; return; }
                        TickQueue.Enqueue(() =>
                        {
                            try
                            {
                                // synthetic clicks never move the real SDL cursor, so
                                // point the game mouse at the target and refresh hover
                                // hit-testing before the events fire
                                CMain.MPoint = new Point(cx, cy);
                                MapControl.MouseLocation = new Point(cx, cy);
                                // refresh control-level hover the same way a real
                                // cursor move would (sets MirControl.MouseControl)
                                var mv = new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.None, 0, cx, cy, 0);
                                MirScene.ActiveScene?.OnMouseMove(mv);
                                var map = GameScene.Scene?.MapControl;
                                map?.UpdateMouseObject();

                                var down = new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left, 1, cx, cy, 0);
                                CMain.CMain_MouseDown(null, down);
                                CMain.CMain_MouseClick(null, down);
                                CMain.CMain_MouseUp(null, down);
                            }
                            catch (Exception ex) { Console.WriteLine("[DebugBridge] clickat error: " + ex.Message); }
                        });
                        result = $"queued clickat {cx},{cy}";
                        return;
                    }
                    if (which == "glinfo")
                    {
                        int dbl = 0, swap = SdlNative.SDL_GL_GetSwapInterval();
                        // SDL_GL_DOUBLEBUFFER = 5
                        SdlNative.SDL_GL_GetAttribute(5, out dbl);
                        result = $"swapInterval={swap} doubleBuffer={dbl}";
                        return;
                    }
                    if (which == "handle")
                    {
                        // disable the CMain layer-back attempt first so this probe
                        // is safe; report both candidate pointers
                        var sdlFocus = SdlNative.SDL_GetKeyboardFocus();
                        result = $"handle=0x{Program.Form.Window.Handle:X} sdlFocus=0x{sdlFocus:X}";
                        return;
                    }
                    if (which == "screen")
                    {
                        var gd = DXManager.GraphicsDevice;
                        var data = new Microsoft.Xna.Framework.Color[gd.PresentationParameters.BackBufferWidth * gd.PresentationParameters.BackBufferHeight];
                        gd.GetBackBufferData(data);
                        var shot = new Microsoft.Xna.Framework.Graphics.Texture2D(gd, gd.PresentationParameters.BackBufferWidth, gd.PresentationParameters.BackBufferHeight);
                        shot.SetData(data);
                        using (var fs = File.OpenWrite(file))
                            shot.SaveAsPng(fs, shot.Width, shot.Height);
                        shot.Dispose();
                        result = $"saved screen -> {file}";
                        return;
                    }
                    if (which == "mapinfo")
                    {
                        var map = GameScene.Scene?.MapControl;
                        if (map == null) { result = "no map"; return; }
                        var c = map.M2CellInfo[MapControl.User.Movement.X, MapControl.User.Movement.Y];
                        var lib0 = Libraries.MapLibs[0];
                        var libBack = c.BackIndex >= 0 ? Libraries.MapLibs[c.BackIndex] : null;
                        result = $"map={map.FileName} size={map.Width}x{map.Height} " +
                                 $"tileLib0Size={lib0.GetSize(0)} backLibSize={(libBack == null ? "n/a" : libBack.GetSize((c.BackImage & 0x1FFFFFFF) - 1).ToString())} " +
                                 $"cell(back={c.BackImage},bi={c.BackIndex},mid={c.MiddleImage},mi={c.MiddleIndex},front={c.FrontImage},fi={c.FrontIndex}) " +
                                 $"floorValid={map.FloorValid}";
                        return;
                    }
                    if (tex == null) { result = "no " + which + " texture"; return; }
                    using (var fs = File.OpenWrite(file))
                        tex.SaveAsPng(fs, tex.Width, tex.Height);
                    result = $"saved {which} -> {file} ({tex.Width}x{tex.Height})";
                }
                catch (Exception ex)
                {
                    result = "error: " + ex.Message;
                }
                finally { done.Set(); }
            });
            done.Wait(5000);
            return result;
        }

        static string HandleTarget(string path)
        {
            string name = GetQuery(path, "name");
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var user = GameScene.User;
                    if (user == null) return;
                    MapObject best = null;
                    int bestDist = int.MaxValue;
                    foreach (var ob in MapControl.Objects.Values)
                    {
                        if (ob == user || ob.Dead || !(ob is MonsterObject)) continue;
                        string obName = ob.Name ?? "";
                        int cut = obName.IndexOf('(');
                        if (cut > 0) obName = obName.Substring(0, cut).TrimEnd();
                        if (!string.IsNullOrEmpty(name) &&
                            obName.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        int dx = ob.CurrentLocation.X - user.CurrentLocation.X;
                        int dy = ob.CurrentLocation.Y - user.CurrentLocation.Y;
                        int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            best = ob;
                        }
                    }
                    if (best == null) return;
                    MapObject.TargetObject = best;
                    MapObject.MouseObjectID = best.ObjectID;
                    Console.WriteLine($"[DebugBridge] targeted {best.Name} at dist {bestDist}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[DebugBridge] target error: " + ex.Message);
                }
            });
            return "queued target" + (name != null ? " name=" + name : "");
        }

        static string HandleWalk(string path)
        {
            int dx = ParseInt(GetQuery(path, "dx"), 1);
            int dy = ParseInt(GetQuery(path, "dy"), 0);
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var user = GameScene.User;
                    if (user == null) return;
                    var target = new Point(user.CurrentLocation.X + dx, user.CurrentLocation.Y + dy);
                    var map = GameScene.Scene.MapControl;
                    var path2 = map.PathFinder.FindPath(user.CurrentLocation, target, 20);
                    if (path2 != null && path2.Count > 0)
                    {
                        map.CurrentPath = path2;
                        map.AutoPath = true;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[DebugBridge] walk error: " + ex.Message);
                }
            });
            return "queued walk";
        }

        static string HandleClick(string path)
        {
            MirControl control = Resolve(GetQuery(path, "path"), GetQuery(path, "id"));
            if (control == null) return "unknown target";

            TickQueue.Enqueue(() =>
            {
                try
                {
                    if (control is MirTextBox box)
                    {
                        box.SetFocus();
                        return;
                    }
                    if (control is Client.MirUi.MirSkinInput skinInput)
                    {
                        skinInput.SetFocus();
                        return;
                    }
                    if (control is MirRichTextLine rich)
                    {
                        var links = rich.GetInteractiveSpans();
                        int linkIdx = ParseInt(GetQuery(path, "link"), links.Count > 0 ? links[0].Index : -1);
                        if (linkIdx >= 0 && rich.TriggerSpanClick(linkIdx))
                            return;
                    }
                    Console.WriteLine($"[DebugBridge] click -> {control.GetType().Name} at {control.Location} parent={control.Parent?.GetType().Name}");
                    var size = control.Size;
                    var args = new MouseEventArgs(MouseButtons.Left, 1,
                        control.Location.X + size.Width / 2, control.Location.Y + size.Height / 2, 0);
                    control.InvokeMouseClick(args);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[DebugBridge] click error: " + ex.Message);
                }
            });
            return "queued click";
        }

        static string HandleText(string path, string body)
        {
            string value = body;
            if (value.StartsWith("value=")) value = value.Substring(6);
            MirControl control = Resolve(GetQuery(path, "path"), GetQuery(path, "id"));
            if (control == null) return "unknown target";
            var box = control as MirTextBox ?? (control as Client.MirUi.MirSkinInput)?.InnerTextBox;
            if (box == null) return "not a textbox";

            TickQueue.Enqueue(() =>
            {
                try
                {
                    box.Text = value;
                    box.SetFocus();
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[DebugBridge] text error: " + ex);
                }
            });
            return "queued text";
        }

        static string HandleChat(string body)
        {
            string value = body;
            if (value.StartsWith("value=")) value = value.Substring(6);
            if (string.IsNullOrEmpty(value)) return "no chat text";

            TickQueue.Enqueue(() =>
            {
                try
                {
                    GameScene.Scene.ChatDialog.SendChat(value);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[DebugBridge] chat error: " + ex);
                }
            });
            return "queued chat";
        }

        static string HandleFocus(string path)
        {
            MirControl control = Resolve(GetQuery(path, "path"), GetQuery(path, "id"));
            var box = control as MirTextBox ?? (control as Client.MirUi.MirSkinInput)?.InnerTextBox;
            if (box == null) return "not a textbox";
            TickQueue.Enqueue(() => box.SetFocus());
            return "queued focus";
        }

        static string HandleMove(string path)
        {
            MirControl control = Resolve(GetQuery(path, "path"), GetQuery(path, "id"));
            if (control == null) return "unknown target";
            int x = ParseInt(GetQuery(path, "x"), int.MinValue);
            int y = ParseInt(GetQuery(path, "y"), int.MinValue);
            int w = ParseInt(GetQuery(path, "w"), int.MinValue);
            int h = ParseInt(GetQuery(path, "h"), int.MinValue);
            bool save = GetQuery(path, "save") == "1";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    if (x != int.MinValue || y != int.MinValue)
                        control.Location = new Point(
                            x != int.MinValue ? x : control.Location.X,
                            y != int.MinValue ? y : control.Location.Y);
                    if (w != int.MinValue || h != int.MinValue)
                        control.Size = new Size(
                            w != int.MinValue ? w : control.Size.Width,
                            h != int.MinValue ? h : control.Size.Height);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[DebugBridge] move error: " + ex);
                }
            });
            int idx = ParseInt(GetQuery(path, "i"), int.MinValue);
            if (save)
            {
                // record the override with the requested values so it survives restarts
                string key = GetQuery(path, "path");
                if (string.IsNullOrEmpty(key))
                {
                    // resolve the stable path for an id-based move
                    key = PathFor(control);
                }
                if (key != null)
                    UiLayout.SetOverride(key,
                        x != int.MinValue ? x : (int?)null,
                        y != int.MinValue ? y : (int?)null,
                        w != int.MinValue ? w : (int?)null,
                        h != int.MinValue ? h : (int?)null,
                        idx != int.MinValue ? idx : (int?)null);
            }
            if (idx != int.MinValue)
            {
                var image = control as MirImageControl;
                if (image != null)
                    TickQueue.Enqueue(() => { try { image.Index = idx; } catch (Exception ex) { Console.WriteLine("[DebugBridge] index error: " + ex.Message); } });
            }
            return "queued move" + (save ? " + saved" : "");
        }

        static string PathFor(MirControl target)
        {
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = null;
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var scene = MirScene.ActiveScene;
                    if (scene == null) return;
                    result = FindPath(scene, scene.GetType().Name, target);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[DebugBridge] path error: " + ex.Message);
                }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        static string FindPath(MirControl control, string path, MirControl target)
        {
            if (ReferenceEquals(control, target)) return path;
            var counts = new Dictionary<string, int>();
            foreach (MirControl child in control.Controls)
            {
                string typeName = child.GetType().Name;
                counts.TryGetValue(typeName, out int ordinal);
                counts[typeName] = ordinal + 1;
                var found = FindPath(child, $"{path}/{typeName}[{ordinal}]", target);
                if (found != null) return found;
            }
            return null;
        }

        static int ParseInt(string s, int fallback)
        {
            return int.TryParse(s, out int v) ? v : fallback;
        }

        static string BuildTargets()
        {
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var dlg = GameScene.Scene?.TargetSelectorDialog;
                    if (dlg == null) { result = "no target selector"; return; }
                    dlg.ForceRefresh();
                    var sb = new StringBuilder();
                    sb.AppendLine($"tab={dlg.ActiveTab} selected={dlg.SelectedTargetId} locked={dlg.LockedTargetId} spellLock={CMain.SpellTargetLock} lang={Settings.Language}");
                    sb.AppendLine($"monsters={dlg.Monsters.Count}");
                    foreach (var m in dlg.Monsters)
                        sb.AppendLine($"  M id={m.ObjectId} name={m.Name} dist={m.Distance} hp={m.PercentHealth}% boss={m.IsBoss}");
                    sb.AppendLine($"players={dlg.Players.Count}");
                    foreach (var p in dlg.Players)
                        sb.AppendLine($"  P id={p.ObjectId} name={p.Name} dist={p.Distance} hp={p.PercentHealth}% hostile={p.IsHostilePlayer}");
                    result = sb.ToString();
                }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        // Nav-graph portals near the player (id, location, target).
        static string BuildPortals(string path)
        {
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var user = GameScene.User;
                    var graph = GameScene.Scene?.WorldNavGraph;
                    if (user == null || graph == null) { result = "no nav graph"; return; }

                    int radius = 20;
                    var rStr = GetQuery(path, "r");
                    if (!string.IsNullOrEmpty(rStr)) int.TryParse(rStr, out radius);

                    var sb = new StringBuilder();
                    foreach (var p in graph.Portals)
                    {
                        int dx = p.SourceX - user.CurrentLocation.X;
                        int dy = p.SourceY - user.CurrentLocation.Y;
                        if (p.SourceMapIndex != GameScene.Scene.MapControl.Index) continue;
                        if (Math.Abs(dx) > radius || Math.Abs(dy) > radius) continue;
                        sb.AppendLine($"P map={p.SourceMapIndex} loc=({p.SourceX},{p.SourceY}) d={Math.Max(Math.Abs(dx), Math.Abs(dy))} targetMap={p.DestMapIndex} target=({p.DestX},{p.DestY}) hole={p.NeedHole} move={p.NeedMove} conq={p.ConquestIndex}");
                    }
                    result = sb.Length == 0 ? "no portals nearby" : sb.ToString().TrimEnd();
                }
                catch (Exception ex) { result = "error: " + ex.Message; }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        // Dead monsters (harvest candidates) + the autopilot's loot state.
        static string BuildCorpses()
        {
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var user = GameScene.User;
                    if (user == null) { result = "no player"; return; }
                    var sb = new StringBuilder();
                    foreach (var ob in MapControl.Objects.Values)
                    {
                        if (!(ob is MonsterObject m) || !m.Dead) continue;
                        int d = Math.Max(Math.Abs(m.CurrentLocation.X - user.CurrentLocation.X),
                                         Math.Abs(m.CurrentLocation.Y - user.CurrentLocation.Y));
                        sb.AppendLine($"C id={m.ObjectID} name={m.Name} loc=({m.CurrentLocation.X},{m.CurrentLocation.Y}) dist={d} ai={m.AI} act={m.CurrentAction}");
                    }
                    result = sb.Length == 0 ? "no corpses" : sb.ToString().TrimEnd();
                }
                catch (Exception ex) { result = "error: " + ex.Message; }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        // Autopilot loot/fight loop state.
        static string BuildLootState()
        {
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var ap = GameScene.Scene?.AutoPilot;
                    if (ap == null) { result = "no autopilot"; return; }
                    var dlg = GameScene.Scene?.TargetSelectorDialog;
                    var user = GameScene.User;
                    var cur = MapObject.TargetObject;
                    result = $"chain={ap.ChainActive} goalKind={ap.GoalKind} lootQuest={(ap.LootQuestId != 0 ? ap.LootQuestId.ToString() : "-")} " +
                             $"fightEngaged={ap.FightEngaged} fightName={ap.FightMonsterName} collectMode={ap.LootCollectMode}\n" +
                             $"selected={dlg?.SelectedTargetId ?? 0} target={(cur == null ? "null" : $"{cur.ObjectID}{(cur.Dead ? " dead" : " alive")}")} " +
                             $"loc=({user?.CurrentLocation.X},{user?.CurrentLocation.Y})";
                }
                catch (Exception ex) { result = "error: " + ex.Message; }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        // Quest list with NPC bindings; /quests?idx=<id> filters one quest and
        // shows the nav-graph NPC node that RouteToQuestNpc would match by index.
        static string BuildQuests(string path)
        {
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var scene = GameScene.Scene;
                    if (GameScene.QuestInfoList == null) { result = "no quest list"; return; }
                    int filter = ParseInt(GetQuery(path, "idx"), -1);
                    var sb = new System.Text.StringBuilder();
                    foreach (var q in GameScene.QuestInfoList)
                    {
                        if (filter >= 0 && q.Index != filter) continue;
                        string byObj = "-", byIdx = "-", giverObj = "-";
                        var nodes = scene.WorldNavGraph?.Npcs;
                        if (nodes != null)
                        {
                            foreach (var node in nodes)
                                if (q.FinishNPCIndex != 0 && node.ObjectID != 0 && node.ObjectID == q.FinishNPCIndex)
                                { byObj = $"{node.Name}@({node.X},{node.Y})m{node.MapIndex}"; break; }
                            foreach (var node in nodes)
                                if (q.FinishNPCIndex != 0 && node.ObjectID == 0 && (uint)node.NpcIndex == q.FinishNPCIndex)
                                { byIdx = $"{node.Name}@({node.X},{node.Y})m{node.MapIndex}"; break; }
                            foreach (var node in nodes)
                                if (q.NPCIndex != 0 && node.ObjectID != 0 && node.ObjectID == q.NPCIndex)
                                { giverObj = $"{node.Name}@({node.X},{node.Y})m{node.MapIndex}"; break; }
                        }
                        string flag = q.FinishNPCIndex == 0 ? " NO-FINISH" : (byObj == "-" ? " UNRESOLVED-FINISH" : "");
                        sb.AppendLine($"quest{q.Index} '{q.Name}' giver={q.NPCIndex}({giverObj}) finish={q.FinishNPCIndex}({byObj}|idxFallback:{byIdx}){flag}");
                    }
                    result = sb.Length == 0 ? "no quests" : sb.ToString().TrimEnd();
                }
                catch (Exception ex) { result = "error: " + ex.Message; }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        // Offscreen UI preview: renders a named dialog into a PNG at an
        // arbitrary scale without touching the live screen.
        //   /ui/shot?dialog=tracking&scale=3   -> writes ui-preview/<name>_xN.png, returns path
        //   /ui/preview?dialog=tracking&scale=3 -> returns the PNG bytes
        //   /ui                                 -> WYSIWYG preview page (all dialogs, zoom)
        // Dialogs: tracking | targets | bigmap | overview | questdetail |
        // questlist, or any public GameScene MirControl field name.
        static string HandleUiShot(string path)
        {
            string name = GetQuery(path, "dialog");
            if (string.IsNullOrEmpty(name)) return "need dialog";
            int scale = Math.Max(1, Math.Min(6, ParseInt(GetQuery(path, "scale"), 2)));

            var png = RenderUiToPng(name, scale, out string error);
            if (png == null) return "error: " + error;

            string dir = "ui-preview";
            System.IO.Directory.CreateDirectory(dir);
            string file = System.IO.Path.Combine(dir, $"{name}_x{scale}.png");
            System.IO.File.WriteAllBytes(file, png);
            return System.IO.Path.GetFullPath(file);
        }

        static object HandleUiPreview(string path)
        {
            string name = GetQuery(path, "dialog");
            if (string.IsNullOrEmpty(name)) return "need dialog";
            int scale = Math.Max(1, Math.Min(6, ParseInt(GetQuery(path, "scale"), 2)));

            var png = RenderUiToPng(name, scale, out string error);
            return png ?? Encoding.UTF8.GetBytes("error: " + error);
        }

        // error text with the first game-side stack frame so preview failures
        // are debuggable straight from the /ui page
        static string UiErrorText(Exception ex)
        {
            string frame = null;
            foreach (var line in (ex.StackTrace ?? "").Split('\n'))
            {
                string t = line.Trim();
                if (t.StartsWith("at Client.") || t.Contains(".MirScenes.") || t.Contains(".MirControls."))
                {
                    frame = t;
                    break;
                }
            }
            return frame != null ? $"{ex.Message} [{frame}]" : ex.Message;
        }

        static byte[] RenderUiToPng(string name, int scale, out string error)
        {
            // bigmap warms a C.RequestMapInfo round-trip on the first pass;
            // render once to trigger it, then again once the reply has landed
            // so the preview shows the actual map image
            if (name.Equals("bigmap", StringComparison.OrdinalIgnoreCase))
            {
                var warm = RenderUiToPngCore(name, scale, out _);
                System.Threading.Thread.Sleep(400);
                return RenderUiToPngCore(name, scale, out error) ?? warm;
            }
            return RenderUiToPngCore(name, scale, out error);
        }

        static byte[] RenderUiToPngCore(string name, int scale, out string error)
        {
            error = null;
            var done = new System.Threading.ManualResetEventSlim(false);
            byte[] rawRgba = null;
            int rawW = 0, rawH = 0;
            string err = null;
            TickQueue.Enqueue(() =>
            {
                Action undoHero = null;
                try
                {
                    // Component gallery renders synthetic/blueprint canvases (works on LoginScene & in-game).
                    if (name.StartsWith("component", StringComparison.OrdinalIgnoreCase))
                    {
                        var canvas = BuildComponentCanvas(name, out string cerr);
                        if (canvas == null) { err = cerr; return; }
                        try { rawRgba = DrawControlToRgba(canvas, scale, out rawW, out rawH, out err); }
                        finally { canvas.Dispose(); }
                        return;
                    }

                    var scene = GameScene.Scene;
                    if (scene == null) { err = "no game scene"; return; }

                    // Synthesize a demo hero (and hero dialogs) before resolving
                    // so hero-only dialogs can be reviewed on a hero-less account.
                    try { undoHero = UiDemoData.EnsureHeroDialogs(scene, name); }
                    catch (Exception ex) { err = "hero: " + UiErrorText(ex); return; }

                    MirControl dialog = ResolveUiDialog(scene, name);
                    if (dialog == null) { err = $"unknown dialog '{name}'"; return; }

                    // Inject demo data (custom JSON or built-in preset) before
                    // any layout refresh runs, so the refreshed layouts see it.
                    Action undoData = null;
                    try
                    {
                        undoData = UiDemoData.Apply(scene, name, dialog, GetCustomUiData(name));
                    }
                    catch (Exception ex)
                    {
                        err = "data: " + ex.Message;
                        return;
                    }

                    try
                    {
                        // Refresh dynamic layouts before drawing.
                        if (dialog is QuestTrackingDialog tracking) tracking.DisplayQuests();
                        if (dialog is BigMapDialog bigMap && name.Equals("overview", StringComparison.OrdinalIgnoreCase))
                            bigMap.OpenWorldOverview();
                        if (dialog is BigMapDialog bigMap2 && name.Equals("bigmap", StringComparison.OrdinalIgnoreCase))
                            bigMap2.SetTargetMap(GameScene.Scene.MapControl.Index);

                        rawRgba = DrawControlToRgba(dialog, scale, out rawW, out rawH, out err);
                    }
                    finally
                    {
                        undoData?.Invoke();
                    }
                }
                catch (Exception ex) { err = UiErrorText(ex); }
                finally { undoHero?.Invoke(); done.Set(); }
            });
            done.Wait(30000);
            if (rawRgba == null || rawW <= 0 || rawH <= 0)
            {
                error = err ?? "timeout";
                return null;
            }

            // Encode PNG off the game thread so parallel /ui/components requests never stall Network.Process() / KeepAlive.
            try
            {
                using var img = SixLabors.ImageSharp.Image.LoadPixelData<SixLabors.ImageSharp.PixelFormats.Rgba32>(rawRgba, rawW, rawH);
                using var ms = new System.IO.MemoryStream();
                SixLabors.ImageSharp.ImageExtensions.SaveAsPng(img, ms);
                error = err;
                return ms.ToArray();
            }
            catch (Exception ex)
            {
                error = UiErrorText(ex);
                return null;
            }
        }

        // Offscreen render of a single control tree into raw RGBA bytes at the given
        // scale; moves the control to (pad,pad), forces it visible and restores
        // both afterwards. Runs on the game thread; PNG compression happens off-thread.
        static byte[] DrawControlToRgba(MirControl dialog, int scale, out int width, out int height, out string error)
        {
            byte[] rawRgba = null;
            width = 0;
            height = 0;
            string err = null;
            Point savedLocation = dialog.Location;
            bool savedVisible = dialog.Visible;

            var gd = DXManager.GraphicsDevice;
            int pad = (dialog is ComponentCanvas || dialog.Size.Width >= 900) ? 12 : 40;
            int logicalW = Math.Max(Settings.ScreenWidth, dialog.Size.Width + pad * 2);
            int logicalH = Math.Max(Settings.ScreenHeight, dialog.Size.Height + pad * 2);
            float effectiveScale = scale;
            const int maxTexDim = 4096;
            if (logicalW * effectiveScale > maxTexDim)
                effectiveScale = Math.Min(effectiveScale, (float)maxTexDim / logicalW);
            if (logicalH * effectiveScale > maxTexDim)
                effectiveScale = Math.Min(effectiveScale, (float)maxTexDim / logicalH);
            int rtW = Math.Max(1, (int)MathF.Floor(logicalW * effectiveScale));
            int rtH = Math.Max(1, (int)MathF.Floor(logicalH * effectiveScale));

            int savedSW = Settings.ScreenWidth;
            int savedSH = Settings.ScreenHeight;
            var rt = new Microsoft.Xna.Framework.Graphics.RenderTarget2D(
                gd, rtW, rtH,
                false, Microsoft.Xna.Framework.Graphics.SurfaceFormat.Color,
                Microsoft.Xna.Framework.Graphics.DepthFormat.None, 0,
                Microsoft.Xna.Framework.Graphics.RenderTargetUsage.PreserveContents);
            try
            {
                Settings.ScreenWidth = Math.Max(savedSW, logicalW);
                Settings.ScreenHeight = Math.Max(savedSH, logicalH);
                dialog.Location = new Point(pad, pad);
                dialog.Visible = true;
                var uiSurface = new global::SlimDX.Direct3D9.Surface(rt, true, effectiveScale);
                DXManager.SetSurface(uiSurface);
                gd.Clear(new Microsoft.Xna.Framework.Color(13, 15, 21));
                dialog.Draw();
                DXManager.SetSurface(DXManager.MainSurface);

                rawRgba = new byte[rt.Width * rt.Height * 4];
                rt.GetData(rawRgba);
                width = rt.Width;
                height = rt.Height;
            }
            catch (Exception ex)
            {
                err = UiErrorText(ex);
                DXManager.SetSurface(DXManager.MainSurface);
            }
            finally
            {
                Settings.ScreenWidth = savedSW;
                Settings.ScreenHeight = savedSH;
                rt.Dispose();
                dialog.Location = savedLocation;
                dialog.Visible = savedVisible;
            }
            error = err;
            return rawRgba;
        }

        // WYSIWYG preview page: every dialog rendered by the real renderer,
        // with per-dialog scale buttons (PNGs are generated on demand) and a
        // per-dialog JSON editor for injecting demo data (POST /ui/data).
        static string BuildUiPage()
        {
            string[] dialogs = UiCatalog();
            var sb = new System.Text.StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta charset='utf-8'><title>Crystal UI Preview</title><style>");
            sb.Append("body{background:#0d0f15;color:#d8cba6;font-family:monospace;margin:16px}");
            sb.Append("h1{font-size:18px} .card{display:inline-block;vertical-align:top;margin:10px;padding:10px;background:#16181f;border:1px solid #3a3220;width:640px}");
            sb.Append("img{image-rendering:auto;display:block;max-width:620px;height:auto;background:#0d0f15}");
            sb.Append("button{background:#26201a;color:#e2b48a;border:1px solid #6a5a34;margin-right:4px;cursor:pointer}");
            sb.Append("button.on{background:#5a4a24;color:#ffe8b0}");
            sb.Append("textarea{width:600px;height:110px;background:#0d0f15;color:#c8e0a8;border:1px solid #3a3220;font-family:monospace;font-size:11px}");
            sb.Append(".data{display:none;margin-top:8px} .err{color:#e08a8a;font-size:12px}");
            sb.Append("details{margin-top:6px} summary{cursor:pointer;color:#8fa8c8}");
            sb.Append("</style></head><body>");
            sb.Append("<h1>Crystal UI Preview (WYSIWYG &mdash; rendered by the game renderer)</h1>");
            sb.Append("<p>Scale: <span id='scales'></span> &nbsp; <button onclick='renderAll()'>Re-render all</button> &nbsp; ");
            sb.Append("<a href='/ui/components' style='color:#8fa8c8'>基础控件库 →</a> &nbsp; ");
            sb.Append("<span style='color:#7a7460'>需客户端已进入游戏；图片随滚动懒加载。每个对话框可展开“数据”注入自定义 JSON。</span></p>");
            sb.Append("<div id='cards'></div>");
            sb.Append(@"<script>
var dialogs = " + System.Text.Json.JsonSerializer.Serialize(dialogs) + @";
var scale = 3;
function renderScales() {
    var el = document.getElementById('scales'); el.innerHTML = '';
    [1,2,3,4,5,6].forEach(function (s) {
        var b = document.createElement('button');
        b.textContent = s + 'x';
        if (s === scale) b.className = 'on';
        b.onclick = function () { scale = s; renderScales(); renderAll(); };
        el.appendChild(b);
    });
}
// Renders are serialized: every /ui/preview request executes on the game
// thread, so firing all card images at once overloads the queue and makes
// some requests time out. One outstanding image request at a time.
var renderQueue = [];
var renderBusy = false;
function enqueueRender(card, d) {
    renderQueue.push({ card: card, d: d });
    pumpRenderQueue();
}
function pumpRenderQueue() {
    if (renderBusy) return;
    var job = renderQueue.shift();
    if (!job) return;
    renderBusy = true;
    renderOne(job.card, job.d, function () { renderBusy = false; pumpRenderQueue(); });
}
function renderOne(card, d, done) {
    var img = card.querySelector('img');
    img.dataset.retried = '';
    var finished = false;
    function fail(msg) {
        if (finished) return; finished = true;
        img.style.display = 'none';
        var e = card.querySelector('.err');
        e.textContent = msg || ('渲染失败: ' + d);
        e.style.display = 'block';
        if (done) done();
    }
    img.onerror = function () {
        // inspect the failing response: only show it when it is error text,
        // a PNG payload means a transient failure — retry once
        if (img.dataset.retried) { fail('渲染失败: ' + d); return; }
        img.dataset.retried = '1';
        fetch('/ui/preview?dialog=' + d + '&scale=' + scale)
            .then(function (r) { return r.headers.get('content-type').indexOf('image/png') >= 0 ? r.blob() : r.text(); })
            .then(function (body) {
                if (body instanceof Blob) {
                    img.src = URL.createObjectURL(body);
                } else {
                    fail(body);
                }
            })
            .catch(function () { fail('网络错误'); });
    };
    img.onload = function () {
        if (finished) return; finished = true;
        img.style.display = 'block';
        card.querySelector('.err').style.display = 'none';
        if (done) done();
    };
    img.src = '/ui/preview?dialog=' + d + '&scale=' + scale + '&t=' + Date.now();
}
function renderAll() {
    renderQueue = []; renderBusy = false;
    var cards = document.getElementById('cards'); cards.innerHTML = '';
    dialogs.forEach(function (d) {
        var card = document.createElement('div'); card.className = 'card';
        var t = document.createElement('div'); t.textContent = d + ' (x' + scale + ')'; t.style.marginBottom = '6px';
        var err = document.createElement('div'); err.className = 'err'; err.style.display = 'none';
        var img = document.createElement('img'); img.loading = 'lazy';
        card.appendChild(t); card.appendChild(img); card.appendChild(err);

        var det = document.createElement('details');
        var sum = document.createElement('summary'); sum.textContent = '数据 / custom data';
        det.appendChild(sum);
        var ta = document.createElement('textarea');
        ta.placeholder = '留空 = 内置演示数据；填写 JSON 覆盖（user/stats/inventory/equipment/trade/storage/goods/npctext/magics/labels/page...）';
        var row = document.createElement('div'); row.style.marginTop = '4px';
        var bLoad = document.createElement('button'); bLoad.textContent = '载入内置';
        bLoad.onclick = function () {
            fetch('/ui/preset?dialog=' + d).then(function (r) { return r.text(); }).then(function (t) { ta.value = t; });
        };
        var bApply = document.createElement('button'); bApply.textContent = '应用并渲染';
        bApply.onclick = function () {
            fetch('/ui/data?dialog=' + d, { method: 'POST', body: ta.value })
                .then(function (r) { return r.text(); })
                .then(function (t) { enqueueRender(card, d); });
        };
        var bClear = document.createElement('button'); bClear.textContent = '恢复客户端数据';
        bClear.onclick = function () {
            fetch('/ui/data?dialog=' + d + '&reset=1', { method: 'POST' })
                .then(function () { ta.value = ''; enqueueRender(card, d); });
        };
        row.appendChild(bLoad); row.appendChild(bApply); row.appendChild(bClear);
        det.appendChild(ta); det.appendChild(row);
        card.appendChild(det);
        cards.appendChild(card);
        enqueueRender(card, d);
    });
}
renderScales(); renderAll();
</script></body></html>");
            return sb.ToString();
        }

        // Every public MirControl-typed dialog field on GameScene, plus the
        // named special views. Names are the /ui/preview&data dialog keys.
        static string[] UiCatalog()
        {
            var names = new List<string>
            {
                "bigmap", "overview", "tracking", "targets", "questlist", "questdetail",
                "character", "character-status", "character-skill", "character-state",
                "inventory", "trade", "guesttrade", "storage", "npcdialog", "npcgoods",
                "npcsubgoods", "npccraftgoods", "refine", "craft", "socket", "inspect",
            };

            var seen = new HashSet<string>(names.Select(UiDemoData.Canonicalize));
            foreach (var f in typeof(GameScene).GetFields(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (!typeof(MirControl).IsAssignableFrom(f.FieldType)) continue;
                string tn = f.FieldType.Name;
                if (!tn.Contains("Dialog") &&
                    f.Name != "DuraStatusPanel" && f.Name != "TimerControl" &&
                    f.Name != "CompassControl" && f.Name != "RollControl")
                    continue;

                // prefer the short name when the special list already covers
                // this dialog ("npcdialog" vs NPCDialogDialog? -> same control)
                string lower = f.Name.ToLowerInvariant();
                string stripped = lower.EndsWith("dialog") ? lower.Substring(0, lower.Length - 6) : lower;
                if (!seen.Add(UiDemoData.Canonicalize(lower))) continue;
                if (seen.Contains(UiDemoData.Canonicalize(stripped))) continue;
                seen.Add(UiDemoData.Canonicalize(stripped));
                names.Add(lower);
            }

            return names.ToArray();
        }

        static MirControl ResolveUiDialog(GameScene scene, string name)
        {
            string lower = UiDemoData.Canonicalize(name);

            switch (lower)
            {
                case "tracking": case "questtracking": return scene.QuestTrackingDialog;
                case "targets": case "targetselector": return scene.TargetSelectorDialog;
                case "bigmap": case "overview": return scene.BigMapDialog;
                case "questdetail": return scene.QuestDetailDialog;
                case "questlist": return scene.QuestListDialog;
                case "character": case "characterstatus": case "characterskill": case "characterstate":
                    return scene.CharacterDialog;
            }

            // Generic fallback: any public MirControl-typed field on GameScene,
            // matched by full field name or by name without the Dialog suffix
            // ("inventory" -> InventoryDialog).
            var fields = scene.GetType().GetFields(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            foreach (var f in fields)
            {
                if (!typeof(MirControl).IsAssignableFrom(f.FieldType)) continue;
                string stripped = f.Name.EndsWith("Dialog", StringComparison.OrdinalIgnoreCase)
                    ? UiDemoData.Canonicalize(f.Name.Substring(0, f.Name.Length - 6))
                    : UiDemoData.Canonicalize(f.Name);
                if (UiDemoData.Canonicalize(f.Name) != lower && stripped != lower) continue;
                return f.GetValue(scene) as MirControl
                    ?? throw new Exception($"field {f.Name} is null (hero-only dialogs need a character with a hero)");
            }
            return null;
        }

        // ---- custom per-dialog data (POST /ui/data) -------------------------

        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> UiCustomData =
            new System.Collections.Concurrent.ConcurrentDictionary<string, string>();

        static string GetCustomUiData(string name)
        {
            UiCustomData.TryGetValue(UiDemoData.Canonicalize(name), out string json);
            return json;
        }

        static string HandleUiPreset(string path)
        {
            string name = GetQuery(path, "dialog");
            if (string.IsNullOrEmpty(name)) return "need dialog";
            return UiDemoData.PresetFor(UiDemoData.Canonicalize(name)) ?? "{}";
        }

        static string HandleUiDataGet(string path)
        {
            string name = GetQuery(path, "dialog");
            if (string.IsNullOrEmpty(name)) return "need dialog";
            var payload = new Dictionary<string, string>
            {
                { "preset", HandleUiPreset(path) },
                { "custom", GetCustomUiData(name) ?? "" },
            };
            return System.Text.Json.JsonSerializer.Serialize(payload);
        }

        static string HandleUiDataPost(string path, string body)
        {
            string name = GetQuery(path, "dialog");
            if (string.IsNullOrEmpty(name)) return "need dialog";
            string key = UiDemoData.Canonicalize(name);

            if (!string.IsNullOrEmpty(GetQuery(path, "reset")))
            {
                UiCustomData.TryRemove(key, out _);
                return "reset";
            }

            if (string.IsNullOrWhiteSpace(body)) return "need json body (or reset=1)";

            // validate JSON before storing so typos fail fast
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
                    return "error: json body must be an object";
            }
            catch (Exception ex)
            {
                return "error: invalid json - " + ex.Message;
            }

            UiCustomData[key] = body;
            return "stored";
        }

        // ---- component gallery (/ui/components) ------------------------------
        // Renders the reusable UI primitives (frames, buttons, labels, item
        // icons) on synthetic canvases so they can be reviewed in isolation.

        sealed class ComponentCanvas : MirControl
        {
            public Action<System.Drawing.Rectangle> Painter;

            public ComponentCanvas(int width, int height)
            {
                Size = new System.Drawing.Size(width, height);
                DrawControlTexture = false;
            }

            protected internal override void DrawControl()
            {
                Painter?.Invoke(new System.Drawing.Rectangle(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height));
            }
        }

        // measured frame sources for the NineSlice component. 950/960: flat
        // leather (lum≈20) → large 128px patches. 961: large-scale floral
        // mottle — a 128px window lands on the dark gaps between flower
        // clusters and tiles into visible black bands, so it keeps a 64px
        // window where the pattern reads as texture (Prguse 950/960/961 are
        // 316x466; zone separators at y~296 and ~380, grid zone above y~140)
        static Client.MirUi.FrameSource SliceSource(int index)
        {
            switch (index)
            {
                case 950: return Client.MirUi.FrameSource.Prguse(950, new System.Drawing.Rectangle(40, 150, 128, 128));
                case 960: return Client.MirUi.FrameSource.Prguse(960, new System.Drawing.Rectangle(40, 60, 128, 128));
                case 961: return Client.MirUi.FrameSource.Prguse(961, new System.Drawing.Rectangle(40, 220, 64, 64));
                default: return Client.MirUi.FrameSource.Prguse(index, new System.Drawing.Rectangle(40, 60, 128, 128));
            }
        }

        static MirControl BuildComponentCanvas(string name, out string error)
        {
            error = null;
            Client.MirUi.UiKit.Prewarm();
            string kind = UiDemoData.Canonicalize(name.Substring("component".Length));
            var canvas = new ComponentCanvas(760, 500);
            var rnd = new System.Drawing.Rectangle(0, 0, 760, 500);

            var blueprint = UiKitScreenBlueprints.TryBuild(kind);
            if (blueprint != null)
            {
                canvas.Dispose();
                return blueprint;
            }

            switch (kind)
            {
                case "uikitab961":
                {
                    // Headline A/B comparison at identical 316x466 size:
                    // Left: raw Prguse#961 | Right: UiKit OrnateBronze
                    canvas.Dispose();
                    canvas = null;
                    int w = 316, h = 466;
                    Libraries.Prguse.TryGetAtlasFrameRegion(961, out _, out _, out _);
                    var canvas2 = new ComponentCanvas(664, h + 38);
                    canvas2.Painter = r =>
                    {
                        Libraries.Prguse.Draw(961, new System.Drawing.Point(r.X + 8, r.Y + 26), System.Drawing.Color.White, true, 1F);
                        Client.MirUi.UiKit.DrawWindowFrame(Client.MirUi.UiThemeKind.OrnateBronze, r.X + 338, r.Y + 26, w, h,
                            Client.MirUi.WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
                    };
                    AddLabel(canvas2, "原帧 Prguse#961 (316x466)", 8, 4, System.Drawing.Color.Silver, width: 312);
                    AddLabel(canvas2, "UiKit OrnateBronze 青铜金 (316x466 无缝/无烘焙)", 338, 4, System.Drawing.Color.FromArgb(245, 220, 154), width: 316);
                    return canvas2;
                }
                case "uikitwindows":
                {
                    // Arbitrary window sizes & chrome variants in OrnateBronze
                    canvas.Dispose();
                    canvas = null;
                    var canvas2 = new ComponentCanvas(992, 310);
                    canvas2.Painter = r => { };
                    BuildWindowVariantRow(canvas2, Client.MirUi.UiThemeKind.OrnateBronze, 6, 28, "OrnateBronze · 青铜鎏金任意尺寸容器与变体");
                    return canvas2;
                }
                case "uikitcontrols":
                {
                    // Left: Complete base interactive widgets | Right: Dragon Vital Orb, HUD Micro-Icons & In-World Target Showcase
                    canvas.Dispose();
                    canvas = null;
                    var canvas2 = new ComponentCanvas(992, 672);
                    canvas2.Painter = r => { };
                    BuildControlShowcaseColumn(canvas2, Client.MirUi.UiThemeKind.OrnateBronze, 6, 8, "OrnateBronze · 基础交互控件");
                    UiKitScreenBlueprints.BuildHudAndVitalsShowcase(canvas2, 500, 8);
                    return canvas2;
                }
                case "frames":
                {
                    canvas.Painter = r =>
                    {
                        Client.MirUi.OrnateFrame.Draw(r.X + 20, r.Y + 20, 340, 240);
                        Client.MirUi.OrnateFrame.Draw(r.X + 380, r.Y + 20, 360, 440);
                    };
                    AddLabel(canvas, "OrnateFrame 340x240", 30, 60, System.Drawing.Color.Silver);
                    AddLabel(canvas, "OrnateFrame 360x440 · 标题从 HeaderInset=y+20 开始", 390, 60, System.Drawing.Color.Silver);
                    var pill = new Client.MirUi.PillButton { Parent = canvas, Location = new System.Drawing.Point(60, 290), Text = "世界地图" };
                    var pill2 = new Client.MirUi.PillButton { Parent = canvas, Location = new System.Drawing.Point(170, 290), Text = "目 标" };
                    var pill3 = new Client.MirUi.PillButton { Parent = canvas, Location = new System.Drawing.Point(280, 290), Text = "LOCK" };
                    break;
                }
                case "buttons":
                {
                    canvas.Painter = r =>
                    {
                        // Title GOTO button family (normal / hover / pressed)
                        int y = r.Y + 40;
                        for (int i = 821; i <= 829; i++)
                        {
                            Libraries.Title.Draw(i, new System.Drawing.Point(r.X + 40 + ((i - 821) % 3) * 110, y + ((i - 821) / 3) * 45), System.Drawing.Color.White, true, 1F);
                        }
                        // common Prguse2 control glyphs
                        int y2 = r.Y + 240;
                        int[] glyphs = { 197, 205, 207, 240, 243, 360, 437, 663, 480, 703, 700, 680 };
                        for (int i = 0; i < glyphs.Length; i++)
                        {
                            Libraries.Prguse2.Draw(glyphs[i], new System.Drawing.Point(r.X + 40 + (i % 6) * 70, y2 + (i / 6) * 45), System.Drawing.Color.White, true, 1F);
                        }
                        int y3 = r.Y + 360;
                        int[] prguse = { 197, 205, 207, 240, 243 };
                        for (int i = 0; i < prguse.Length; i++)
                        {
                            Libraries.Prguse.Draw(prguse[i], new System.Drawing.Point(r.X + 40 + i * 70, y3), System.Drawing.Color.White, true, 1F);
                        }
                    };
                    AddLabel(canvas, "Title 821-829 (GO TO / LOCATION / WORLD MAP 三态)", 40, 20, System.Drawing.Color.Silver);
                    AddLabel(canvas, "Prguse2 常用控件符号", 40, 220, System.Drawing.Color.Silver);
                    AddLabel(canvas, "Prguse 滚动/关闭符号", 40, 340, System.Drawing.Color.Silver);
                    break;
                }
                case "labels":
                {
                    var colours = new[]
                    {
                        System.Drawing.Color.White, System.Drawing.Color.Gold,
                        System.Drawing.Color.Tomato, System.Drawing.Color.LawnGreen,
                        System.Drawing.Color.DeepSkyBlue, System.Drawing.Color.FromArgb(255, 226, 180),
                    };
                    for (int i = 0; i < colours.Length; i++)
                    {
                        AddLabel(canvas, $"描边标签 {i} · 文字样式示例", 40, 30 + i * 40, colours[i], outline: true, size: 10);
                        AddLabel(canvas, $"无描边标签 {i} · 文字样式示例", 380, 30 + i * 40, colours[i], outline: false, size: 10);
                    }
                    break;
                }
                case "slice950":
                case "slice960":
                case "slice961":
                {
                    // side-by-side: raw baked frame (left) vs NineSlice
                    // assembled from the same frame (right), same size
                    int idx = int.Parse(kind.Substring("slice".Length));
                    canvas.Dispose();
                    canvas = null;
                    var src = SliceSource(idx);
                    if (!Libraries.Prguse.TryGetAtlasFrameRegion(idx, out var tex, out var fr, out var sc))
                    {
                        error = $"frame {idx} not in atlas";
                        return null;
                    }
                    int w = (int)(fr.Width / sc), h = (int)(fr.Height / sc);
                    var canvas2 = new ComponentCanvas(w * 2 + 60, h + 40);
                    int idxCopy = idx;
                    canvas2.Painter = r =>
                    {
                        Libraries.Prguse.Draw(idxCopy, new System.Drawing.Point(r.X + 10, r.Y + 20), System.Drawing.Color.White, true, 1F);
                        NineSlice.Draw(r.X + w + 40, r.Y + 20, w, h, src);
                    };
                    AddLabel(canvas2, $"原帧 {w}x{h}", 10, 2, System.Drawing.Color.Silver);
                    AddLabel(canvas2, $"NineSlice 同尺寸 {w}x{h}", w + 40, 2, System.Drawing.Color.Silver);
                    return canvas2;
                }
                case "slicesize":
                {
                    // free composition: one FrameSource at arbitrary sizes
                    canvas.Dispose();
                    canvas = null;
                    var src = SliceSource(950);
                    var canvas2 = new ComponentCanvas(760, 500);
                    canvas2.Painter = r =>
                    {
                        NineSlice.Draw(r.X + 10, r.Y + 20, 220, 300, src);
                        NineSlice.Draw(r.X + 250, r.Y + 20, 490, 300, src);
                        NineSlice.Draw(r.X + 10, r.Y + 340, 315, 150, src);
                        NineSlice.Draw(r.X + 345, r.Y + 340, 395, 150, src);
                    };
                    AddLabel(canvas2, "自由尺寸组合（全部来自 Prguse#950 的材质）", 10, 2, System.Drawing.Color.Silver);
                    return canvas2;
                }
                case "sliceparts":
                {
                    // magnified view of the exact pieces NineSlice cuts from
                    // Prguse#960, with the atlas region origin marked — used
                    // to debug piece sourcing (baked content / offsets).
                    canvas.Dispose();
                    canvas = null;
                    if (!Libraries.Prguse.TryGetAtlasFrameRegion(961, out var tex, out var fr, out var scale))
                    {
                        error = "frame 961 not in atlas";
                        return null;
                    }
                    var canvas2 = new ComponentCanvas(900, 620);
                    var off = Libraries.Prguse.GetOffSet(961);
                    var size = Libraries.Prguse.GetSize(961);
                    int fw = (int)(fr.Width / scale), fh = (int)(fr.Height / scale);
                    int texX = fr.X, texY = fr.Y;
                    var patch = SliceSource(961).InteriorPatch;
                    canvas2.Painter = r =>
                    {
                        void Piece(int sx, int sy, int sw, int sh, int dx, int dy, int zoom)
                        {
                            var source = new Microsoft.Xna.Framework.Rectangle(
                                texX + (int)(sx * scale), texY + (int)(sy * scale),
                                Math.Max(1, (int)(sw * scale)), Math.Max(1, (int)(sh * scale)));
                            DXManager.DrawAtlas(tex, source,
                                new Microsoft.Xna.Framework.Rectangle(dx, dy, sw * zoom, sh * zoom),
                                System.Drawing.Color.White, 1f, false,
                                Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
                            DXManager.StrokeRect(new System.Drawing.Rectangle(dx, dy, sw * zoom, sh * zoom),
                                System.Drawing.Color.FromArgb(255, 80, 160, 255), 1);
                        }
                        // full atlas region at 1x, lime pixel = region origin
                        Piece(0, 0, fw, fh, r.X + 20, r.Y + 60, 1);
                        DXManager.FillRect(new System.Drawing.Rectangle(r.X + 20, r.Y + 60, 4, 4), System.Drawing.Color.Lime);
                        // current NineSlice cuts: TL corner, left strip tile,
                        // BL corner, top strip tile, bottom strip tile, patch
                        Piece(0, 0, 32, 32, r.X + 350, r.Y + 60, 3);
                        Piece(0, fh - 46, 32, 46, r.X + 350, r.Y + 170, 3);
                        Piece(32, 0, 128, 18, r.X + 470, r.Y + 60, 2);
                        Piece(32, fh - 46, 128, 46, r.X + 470, r.Y + 110, 2);
                        Piece(0, 32, 18, 128, r.X + 350, r.Y + 330, 2);
                        Piece(patch.X, patch.Y, patch.Width, patch.Height, r.X + 450, r.Y + 330, 1);
                    };
                    AddLabel(canvas2, $"region {fw}x{fh} · GetOffSet({off.X},{off.Y}) · GetSize({size.Width}x{size.Height}) · lime=region(0,0)", 20, 20, System.Drawing.Color.Silver);
                    AddLabel(canvas2, "TL 0,0,32,32 x3", 350, 45, System.Drawing.Color.Silver);
                    AddLabel(canvas2, "BL 0,fh-46,32,46 x3", 350, 155, System.Drawing.Color.Silver);
                    AddLabel(canvas2, "topstrip 32,0,128,18 x2", 470, 45, System.Drawing.Color.Silver);
                    AddLabel(canvas2, "bottomstrip 32,fh-46,128,46 x2", 470, 250, System.Drawing.Color.Silver);
                    AddLabel(canvas2, "leftstrip 0,32,18,128 x2", 350, 315, System.Drawing.Color.Silver);
                    AddLabel(canvas2, $"patch {patch.X},{patch.Y},128,128 x1", 450, 315, System.Drawing.Color.Silver);
                    return canvas2;
                }
                case "tex950":
                case "tex960":
                case "tex961":
                case "tex820":
                {
                    // raw source frame renders for 9-slice measurement
                    int idx = int.Parse(kind.Substring(3));
                    var lib = idx == 820 ? Libraries.Title : Libraries.Prguse;
                    canvas.Dispose();
                    canvas = null;
                    if (!lib.TryGetAtlasFrameRegion(idx, out var tex, out var fr, out var scale))
                    {
                        error = $"frame {idx} not in atlas";
                        return null;
                    }
                    var w = (int)(fr.Width / scale);
                    var h = (int)(fr.Height / scale);
                    var canvas2 = new ComponentCanvas(w + 40, h + 40);
                    int idxCopy = idx;
                    var libCopy = lib;
                    canvas2.Painter = r => libCopy.Draw(idxCopy, new System.Drawing.Point(r.X + 20, r.Y + 20), System.Drawing.Color.White, true, 1F);
                    return canvas2;
                }
                case "icons":
                {
                    var types = new[] { "Weapon", "Armour", "Helmet", "Necklace", "Bracelet", "Ring",
                                        "Belt", "Boots", "Stone", "Torch", "Potion", "Ore",
                                        "Meat", "Scroll", "Gem", "Book" };
                    canvas.Painter = r => { };
                    int slot = 0;
                    foreach (var t in types)
                    {
                        var info = GameScene.ItemInfoList.FirstOrDefault(x => x.Type == (ItemType)Enum.Parse(typeof(ItemType), t));
                        if (info == null) continue;
                        int cx = 40 + (slot % 8) * 88, cy = 60 + (slot / 8) * 110;
                        var item = new UserItem(info);
                        var ic = new MirImageControl
                        {
                            Library = Libraries.Items,
                            Index = info.Image,
                            Location = new System.Drawing.Point(cx, cy),
                            Parent = canvas,
                        };
                        AddLabel(canvas, info.FriendlyName, cx - 8, cy + 50, System.Drawing.Color.Silver, outline: true, size: 8, width: 90);
                        slot++;
                    }
                    if (slot == 0) { error = "item info list empty (log in first)"; canvas.Dispose(); return null; }
                    break;
                }
                default:
                    canvas.Dispose();
                    error = $"unknown component '{name}'";
                    return null;
            }
            return canvas;
        }

        static void AddLabel(MirControl parent, string text, int x, int y,
                             System.Drawing.Color colour, bool outline = true, int size = 10, int width = 320)
        {
            int lines = string.IsNullOrEmpty(text) ? 1 : text.Split('\n').Length;
            int height = Math.Max(24, lines * (size + 8) + 6);
            _ = new MirLabel
            {
                AutoSize = false,
                BackColour = System.Drawing.Color.Transparent,
                DrawFormat = TextFormatFlags.Default,
                Font = new System.Drawing.Font(Settings.FontName, size),
                ForeColour = colour,
                Location = new System.Drawing.Point(x, y),
                NotControl = true,
                OutLine = outline,
                Parent = parent,
                Size = new System.Drawing.Size(width, height),
                Text = text,
                Visible = true,
            };
        }

        static void BuildWindowVariantRow(MirControl parent, Client.MirUi.UiThemeKind theme, int x0, int y0, string title)
        {
            var titleCol = System.Drawing.Color.FromArgb(245, 220, 154);
            AddLabel(parent, title, x0, y0 - 22, titleCol, size: 10, width: 520);

            // 1. Standard Heavy-Footer Window with ornate corner filigree (220x260)
            var w1 = new Client.MirUi.MirWindowFrame
            {
                Parent = parent, Location = new System.Drawing.Point(x0, y0), Size = new System.Drawing.Size(220, 260),
                Theme = theme, FooterStyle = Client.MirUi.WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = "带角花底栏窗口", Movable = false,
            };
            var c1 = w1.ContentBounds;
            AddLabel(w1, "HeavyBar\n带底部角花金纹\n适合常规功能对话框", c1.X + 8, c1.Y + 12, System.Drawing.Color.Silver, size: 8, width: 180);

            // 2. Compact Slim-Bottom Window (180x260)
            var w2 = new Client.MirUi.MirWindowFrame
            {
                Parent = parent, Location = new System.Drawing.Point(x0 + 236, y0), Size = new System.Drawing.Size(180, 260),
                Theme = theme, FooterStyle = Client.MirUi.WindowFooterStyle.Slim, ShowWatermark = true,
                Title = "紧凑细底栏", Movable = false,
            };
            var c2 = w2.ContentBounds;
            var box2 = new Client.MirUi.MirInsetBox { Parent = w2, Theme = theme, Location = new System.Drawing.Point(c2.X + 4, c2.Y + 4), Size = new System.Drawing.Size(c2.Width - 8, c2.Height - 8) };
            AddLabel(box2, "MirInsetBox\n内凹内容区", 10, 14, System.Drawing.Color.Silver, size: 8, width: 130);

            // 3. Wide Multi-Zone Window with Dividers & SectionHeader (340x168)
            var w3 = new Client.MirUi.MirWindowFrame
            {
                Parent = parent, Location = new System.Drawing.Point(x0 + 432, y0), Size = new System.Drawing.Size(340, 168),
                Theme = theme, FooterStyle = Client.MirUi.WindowFooterStyle.Slim, ShowWatermark = false,
                Title = "宽幅分栏容器 (340x168)", Movable = false,
            };
            var c3 = w3.ContentBounds;
            _ = new Client.MirUi.MirSectionHeader { Parent = w3, Theme = theme, Location = new System.Drawing.Point(c3.X + 2, c3.Y + 2), Size = new System.Drawing.Size(c3.Width - 4, 22), Text = "MirSectionHeader · 区域小标题" };
            _ = new Client.MirUi.MirDivider { Parent = w3, Theme = theme, Orientation = Client.MirUi.DividerOrientation.Horizontal, Location = new System.Drawing.Point(c3.X + 4, c3.Y + 32), Size = new System.Drawing.Size(c3.Width - 8, 6) };
            _ = new Client.MirUi.MirDivider { Parent = w3, Theme = theme, Orientation = Client.MirUi.DividerOrientation.Vertical, Location = new System.Drawing.Point(c3.X + c3.Width / 2 - 3, c3.Y + 42), Size = new System.Drawing.Size(6, c3.Height - 46) };
            AddLabel(w3, "左栏内容区", c3.X + 12, c3.Y + 54, System.Drawing.Color.Silver, size: 8, width: 120);
            AddLabel(w3, "右栏内容区", c3.X + c3.Width / 2 + 12, c3.Y + 54, System.Drawing.Color.Silver, size: 8, width: 120);

            // 4. Headerless Card + Floating Tooltip below w3
            var w4 = new Client.MirUi.MirWindowFrame
            {
                Parent = parent, Location = new System.Drawing.Point(x0 + 432, y0 + 178), Size = new System.Drawing.Size(160, 82),
                Theme = theme, FooterStyle = Client.MirUi.WindowFooterStyle.Slim, ShowHeader = false, ShowWatermark = false, Movable = false,
            };
            AddLabel(w4, "无标题栏卡片", 20, 28, System.Drawing.Color.Silver, size: 8, width: 120);

            _ = new Client.MirUi.MirTooltipFrame
            {
                Parent = parent, Location = new System.Drawing.Point(x0 + 604, y0 + 178), Size = new System.Drawing.Size(168, 82),
                Theme = theme, Title = "裁决之杖 +7", Body = "攻击 0-37 · 持久 32/32\n需要等级 30",
            };

            // 5. Clean Heavy-Footer Window without bottom corner gold filigree (192x260)
            var w5 = new Client.MirUi.MirWindowFrame
            {
                Parent = parent, Location = new System.Drawing.Point(x0 + 786, y0), Size = new System.Drawing.Size(192, 260),
                Theme = theme, FooterStyle = Client.MirUi.WindowFooterStyle.HeavyBarClean, ShowWatermark = true,
                Title = "无角花底栏 (192x260)", Movable = false,
            };
            var c5 = w5.ContentBounds;
            var box5 = new Client.MirUi.MirInsetBox { Parent = w5, Theme = theme, Location = new System.Drawing.Point(c5.X + 2, c5.Y + 2), Size = new System.Drawing.Size(c5.Width - 18, c5.Height - 4) };
            AddLabel(box5, "HeavyBarClean\n去底角金纹\n适合紧凑侧边栏\n与辅助工具面板", 8, 12, System.Drawing.Color.Silver, size: 8, width: 136);
            _ = new Client.MirUi.MirSkinScrollBar { Parent = w5, Theme = theme, Location = new System.Drawing.Point(c5.Right - 14, c5.Y + 2), Size = new System.Drawing.Size(12, c5.Height - 4), Maximum = 10, Value = 3 };
        }

        static void BuildControlShowcaseColumn(MirControl parent, Client.MirUi.UiThemeKind theme, int x0, int y0, string heading)
        {
            var box = new Client.MirUi.MirWindowFrame
            {
                Parent = parent, Location = new System.Drawing.Point(x0, y0), Size = new System.Drawing.Size(486, 656),
                Theme = theme, FooterStyle = Client.MirUi.WindowFooterStyle.Slim, ShowWatermark = true,
                Title = heading, ShowCloseButton = true, Movable = false,
            };
            var c = box.ContentBounds;
            int lx = c.X + 8;
            int ly = c.Y + 6;
            int cw = c.Width - 16;

            // Row 1: Standard 3-Slice Buttons (Normal / Hover / Pressed / Disabled / Accent)
            AddLabel(box, "1. 标准 3-Slice 按钮（任意宽度 · 中英文自适应）", lx, ly, System.Drawing.Color.Silver, size: 8, width: cw);
            ly += 20;
            var bN = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx, ly), Size = new System.Drawing.Size(80, 24), Text = "普通态" };
            var bH = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx + 86, ly), Size = new System.Drawing.Size(80, 24), Text = "悬停态" };
            bH.ForcePreviewState(hover: true, pressed: false);
            var bP = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx + 172, ly), Size = new System.Drawing.Size(80, 24), Text = "按下态" };
            bP.ForcePreviewState(hover: false, pressed: true);
            var bD = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx + 258, ly), Size = new System.Drawing.Size(80, 24), Text = "禁用态" };
            bD.ForcePreviewState(hover: false, pressed: false, disabled: true);
            var bA = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Variant = Client.MirUi.MirButtonVariant.Accent, Location = new System.Drawing.Point(lx + 344, ly), Size = new System.Drawing.Size(96, 24), Text = "锁定目标" };
            ly += 34;

            // Row 2: Hero Crest Buttons + Slim Buttons
            AddLabel(box, "2. 纹章主按钮 (Hero) & 紧凑工具按钮 (Slim)", lx, ly, System.Drawing.Color.Silver, size: 8, width: cw);
            ly += 20;
            _ = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Variant = Client.MirUi.MirButtonVariant.Hero, Location = new System.Drawing.Point(lx, ly), Size = new System.Drawing.Size(166, 33), Text = "世界地图 WORLD MAP" };
            var heroH = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Variant = Client.MirUi.MirButtonVariant.Hero, Location = new System.Drawing.Point(lx + 174, ly), Size = new System.Drawing.Size(124, 33), Text = "立即传送" };
            heroH.ForcePreviewState(hover: true, pressed: false);
            _ = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Variant = Client.MirUi.MirButtonVariant.Slim, Location = new System.Drawing.Point(lx + 306, ly + 8), Size = new System.Drawing.Size(44, 18), Text = "中文" };
            var slimH = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Variant = Client.MirUi.MirButtonVariant.Slim, Location = new System.Drawing.Point(lx + 354, ly + 8), Size = new System.Drawing.Size(44, 18), Text = "EN" };
            slimH.ForcePreviewState(hover: true, pressed: false);
            _ = new Client.MirUi.MirSkinButton { Parent = box, Theme = theme, Variant = Client.MirUi.MirButtonVariant.Slim, Location = new System.Drawing.Point(lx + 402, ly + 8), Size = new System.Drawing.Size(38, 18), Text = "收起" };
            ly += 44;

            // Row 3: Tab Bar
            AddLabel(box, "3. 3-Slice 页签栏 (MirSkinTabBar)", lx, ly, System.Drawing.Color.Silver, size: 8, width: cw);
            ly += 20;
            var tabs = new Client.MirUi.MirSkinTabBar { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx, ly), Size = new System.Drawing.Size(cw, 24) };
            tabs.SetTabs("全部任务", "主线剧情", "附近怪物(6)", "在线玩家(2)");
            tabs.SelectedIndex = 2;
            ly += 34;

            // Row 4: SectionHeader & Dividers
            AddLabel(box, "4. 区域标题条 & 水平/垂直分隔线", lx, ly, System.Drawing.Color.Silver, size: 8, width: cw);
            ly += 20;
            _ = new Client.MirUi.MirSectionHeader { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx, ly), Size = new System.Drawing.Size(cw, 22), Text = "NPC / 传送点列表 · SectionHeader" };
            ly += 28;
            _ = new Client.MirUi.MirDivider { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx, ly), Size = new System.Drawing.Size(cw, 6) };
            ly += 16;

            // Row 5: CheckBoxes + Text Inputs
            AddLabel(box, "5. 复选框 & 输入框（普通 / 聚焦高亮）", lx, ly, System.Drawing.Color.Silver, size: 8, width: cw);
            ly += 20;
            _ = new Client.MirUi.MirSkinCheckBox { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx, ly + 3), Size = new System.Drawing.Size(110, 18), Text = "仅看在线", Checked = true };
            _ = new Client.MirUi.MirSkinCheckBox { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx + 112, ly + 3), Size = new System.Drawing.Size(106, 18), Text = "自动拾取", Checked = false };
            _ = new Client.MirUi.MirSkinInput { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx + 220, ly), Size = new System.Drawing.Size(106, 24), Placeholder = "搜索物品..." };
            var inpFocus = new Client.MirUi.MirSkinInput { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx + 332, ly), Size = new System.Drawing.Size(108, 24), Text = "屠龙宝刀", ForceFocusedPreview = true };
            _ = inpFocus;
            ly += 34;

            // Row 6: Progress Bars (Standard & Slim)
            AddLabel(box, "6. 金属质感进度条 (HP / MP / XP / Gold / Slim)", lx, ly, System.Drawing.Color.Silver, size: 8, width: cw);
            ly += 20;
            _ = new Client.MirUi.MirSkinProgressBar { Parent = box, Theme = theme, Tone = Client.MirUi.MirProgressTone.Hp, Location = new System.Drawing.Point(lx, ly), Size = new System.Drawing.Size(214, 18), Ratio = 0.78f, LabelText = "HP 780 / 1000" };
            _ = new Client.MirUi.MirSkinProgressBar { Parent = box, Theme = theme, Tone = Client.MirUi.MirProgressTone.Mp, Location = new System.Drawing.Point(lx + 224, ly), Size = new System.Drawing.Size(214, 18), Ratio = 0.52f, LabelText = "MP 312 / 600" };
            ly += 24;
            _ = new Client.MirUi.MirSkinProgressBar { Parent = box, Theme = theme, Tone = Client.MirUi.MirProgressTone.Xp, Location = new System.Drawing.Point(lx, ly), Size = new System.Drawing.Size(214, 16), Ratio = 0.64f, LabelText = "EXP 64.0%" };
            _ = new Client.MirUi.MirSkinProgressBar { Parent = box, Theme = theme, Style = Client.MirUi.MirProgressStyle.Slim, Tone = Client.MirUi.MirProgressTone.Gold, Location = new System.Drawing.Point(lx + 224, ly + 3), Size = new System.Drawing.Size(214, 10), Ratio = 0.85f };
            ly += 28;

            // Row 7: Item Slots + Inset Box + Scrollbar
            AddLabel(box, "7. 物品格（普通 / 悬停 / 选中）+ 内凹框 + 滚动条", lx, ly, System.Drawing.Color.Silver, size: 8, width: cw);
            ly += 20;
            int[] sampleImgs = { 1, 20, 45, 70, 100 };
            for (int i = 0; i < 5; i++)
            {
                int imgIdx = GameScene.ItemInfoList.Count > i ? GameScene.ItemInfoList[Math.Min(i * 12, GameScene.ItemInfoList.Count - 1)].Image : sampleImgs[i];
                var slot = new Client.MirUi.MirItemSlot
                {
                    Parent = box, Theme = theme,
                    Location = new System.Drawing.Point(lx + i * 44, ly),
                    ItemImageIndex = imgIdx,
                    Count = i == 3 ? 25 : 1,
                    ForceHoverPreview = (i == 1),
                    Selected = (i == 2),
                };
                _ = slot;
            }
            var demoInset = new Client.MirUi.MirInsetBox { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx + 230, ly), Size = new System.Drawing.Size(192, 118) };
            AddLabel(demoInset, "• 比奇城安全区 (332,268)\n• 武器店老板 (297,303)\n• 药店掌柜 (324,291)\n• 仓库保管员 (301,257)\n• 边界村传送员 (288,615)", 10, 8, System.Drawing.Color.FromArgb(228, 224, 212), size: 8, width: 172);
            _ = new Client.MirUi.MirSkinScrollBar { Parent = box, Theme = theme, Location = new System.Drawing.Point(lx + 426, ly), Size = new System.Drawing.Size(12, 118), Maximum = 10, Value = 4 };

            // Floating Tooltip under slots
            _ = new Client.MirUi.MirTooltipFrame
            {
                Parent = box, Theme = theme, Location = new System.Drawing.Point(lx, ly + 42), Size = new System.Drawing.Size(218, 76),
                Title = "井中月 (极品)", Body = "攻击 7-25 · 准确 +2\n重量 58 · 需要等级 28",
            };
        }

        static string BuildComponentsPage()
        {
            string[] components = {
                "component-uikit-ab961",
                "component-uikit-windows",
                "component-uikit-controls",
                "component-uikit-tooltips",
                "component-uikit-desktop-hud",
                "component-uikit-hud-chat",
                "component-uikit-char-inv",
                "component-uikit-skill-trade",
                "component-uikit-login-select",
                "component-uikit-npc-shop",
                "component-uikit-quest-mail",
                "component-uikit-guild-social",
                "component-uikit-storage-market",
                "component-uikit-map-option",
                "component-uikit-mobile-hud",
                "component-uikit-mobile-skills",
                "component-slice961",
                "component-slice950",
                "component-slicesize",
                "component-buttons",
                "component-labels",
                "component-icons",
            };
            var sb = new System.Text.StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta charset='utf-8'><title>Crystal UI Components</title><style>");
            sb.Append("body{background:#0d0f15;color:#d8cba6;font-family:monospace;margin:16px}");
            sb.Append("h1{font-size:18px} .card{display:inline-block;vertical-align:top;margin:10px;padding:10px;background:#16181f;border:1px solid #3a3220;width:1060px}");
            sb.Append("img{image-rendering:auto;display:block;max-width:1040px;height:auto;background:#0d0f15}");
            sb.Append("button{background:#26201a;color:#e2b48a;border:1px solid #6a5a34;margin-right:4px;cursor:pointer}");
            sb.Append("button.on{background:#5a4a24;color:#ffe8b0}");
            sb.Append(".err{color:#e08a8a;font-size:12px;display:none}");
            sb.Append("</style></head><body>");
            sb.Append("<h1>Crystal UI Components (基础控件库)</h1>");
            sb.Append("<p>Scale: <span id='scales'></span> &nbsp; <button onclick='renderAll()'>Re-render all</button> &nbsp; ");
            sb.Append("<a href='/ui' style='color:#8fa8c8'>返回对话框总览 →</a></p>");
            sb.Append("<div id='cards'></div>");
            sb.Append(@"<script>
var components = " + System.Text.Json.JsonSerializer.Serialize(components) + @";
var scale = 2;
function renderScales() {
    var el = document.getElementById('scales'); el.innerHTML = '';
    [1,2,3,4].forEach(function (s) {
        var b = document.createElement('button');
        b.textContent = s + 'x';
        if (s === scale) b.className = 'on';
        b.onclick = function () { scale = s; renderScales(); renderAll(); };
        el.appendChild(b);
    });
}
function renderAll() {
    var cards = document.getElementById('cards'); cards.innerHTML = '';
    components.forEach(function (d) {
        var card = document.createElement('div'); card.className = 'card';
        var t = document.createElement('div'); t.textContent = d + ' (x' + scale + ')'; t.style.marginBottom = '6px';
        var err = document.createElement('div'); err.className = 'err';
        var img = document.createElement('img'); img.loading = 'lazy';
        img.onerror = function () {
            fetch('/ui/preview?dialog=' + d + '&scale=' + scale).then(function (r) { return r.text(); }).then(function (t) { err.textContent = t; err.style.display = 'block'; });
        };
        img.src = '/ui/preview?dialog=' + d + '&scale=' + scale + '&t=' + Date.now();
        card.appendChild(t); card.appendChild(img); card.appendChild(err);
        cards.appendChild(card);
    });
}
renderScales(); renderAll();
</script></body></html>");
            return sb.ToString();
        }

        // Synthesize a game KeyDown (e.g. /key?key=B opens/closes the big map,
        // /key?key=M the minimap). Raises the scene's KeyDown handlers via the
        // event's backing field so keybind logic runs exactly as when typed.
        static string HandleKey(string path)
        {
            string keyName = GetQuery(path, "key");
            if (string.IsNullOrEmpty(keyName)) return "need key";

            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "queued";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var scene = MirScene.ActiveScene;
                    if (scene == null) { result = "no scene"; return; }
                    var key = (System.Windows.Forms.Keys)Enum.Parse(typeof(System.Windows.Forms.Keys), keyName, true);
                    var mi = scene.GetType().GetMethod("GameScene_KeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (mi == null) { result = "no key handler method"; return; }
                    mi.Invoke(scene, new object[] { scene, new System.Windows.Forms.KeyEventArgs(key) });
                    result = $"sent {key}";
                }
                catch (Exception ex) { result = "error: " + ex.Message; }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        static string BuildNav()
        {
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var scene = GameScene.Scene;
                    if (scene == null) { result = "no game scene"; return; }
                    var g = scene.WorldNavGraph;
                    var ap = scene.AutoPilot;
                    result = $"mapIndex={scene.MapControl?.Index ?? -1} title={scene.MapControl?.Title ?? ""} loc=({GameScene.User?.CurrentLocation.X},{GameScene.User?.CurrentLocation.Y}) " +
                             $"graph={(g == null ? "null" : $"maps={g.Maps.Count},portals={g.Portals.Count},npcs={g.Npcs.Count},spawns={g.Spawns.Count}")} " +
                             $"autopilot={(ap != null && ap.IsActive ? ap.CurrentStatusText : "idle")}";
                }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        static string HandleLanguage(string path)
        {
            string lang = GetQuery(path, "lang") ?? "Chinese";
            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    if (GameScene.Scene != null)
                    {
                        GameScene.Scene.SwitchLanguage(lang);
                        result = $"switched lang={Settings.Language}";
                    }
                }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        static string HandleLock(string path)
        {
            string idStr = GetQuery(path, "id");
            string tabStr = GetQuery(path, "tab");
            bool toggle = GetQuery(path, "toggle") == "1";
            bool clear = GetQuery(path, "clear") == "1";

            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var dlg = GameScene.Scene?.TargetSelectorDialog;
                    if (dlg == null) { result = "no target selector"; return; }
                    if (!string.IsNullOrEmpty(tabStr))
                        dlg.SetActiveTab(tabStr.StartsWith("p", StringComparison.OrdinalIgnoreCase)
                            ? Client.MirScenes.Dialogs.TargetTabKind.Players
                            : Client.MirScenes.Dialogs.TargetTabKind.Monsters);

                    if (clear)
                        dlg.ClearLock();
                    else if (uint.TryParse(idStr, out uint id) && id != 0)
                        dlg.LockTarget(id);
                    else if (toggle)
                        dlg.ToggleLock();

                    result = $"tab={dlg.ActiveTab} selected={dlg.SelectedTargetId} locked={dlg.LockedTargetId} spellLock={CMain.SpellTargetLock}";
                }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        static string HandleAutoPath(string path)
        {
            bool cancel = GetQuery(path, "cancel") == "1";
            int mapIdx = ParseInt(GetQuery(path, "map"), -1);
            int x = ParseInt(GetQuery(path, "x"), -1);
            int y = ParseInt(GetQuery(path, "y"), -1);
            int npcIdx = ParseInt(GetQuery(path, "npc"), -1);
            int monIdx = ParseInt(GetQuery(path, "monster"), -1);
            string label = GetQuery(path, "label");

            var done = new System.Threading.ManualResetEventSlim(false);
            string result = "no game scene";
            TickQueue.Enqueue(() =>
            {
                try
                {
                    var ap = GameScene.Scene?.AutoPilot;
                    if (ap == null) { result = "no autopilot"; return; }

                    if (cancel)
                    {
                        ap.Cancel();
                        result = "cancelled";
                        return;
                    }

                    bool started = false;
                    if (npcIdx > 0)
                        started = ap.StartRouteToNpc(npcIdx, label);
                    else if (monIdx > 0)
                        started = ap.StartRouteToMonster(monIdx, label);
                    else if (x >= 0 && y >= 0)
                    {
                        int targetMap = mapIdx >= 0 ? mapIdx : (GameScene.Scene.MapControl?.Index ?? 0);
                        started = ap.StartRouteToCoord(targetMap, new Point(x, y), label);
                    }

                    result = started ? $"started: {ap.CurrentStatusText}" : "route_failed";
                }
                finally { done.Set(); }
            });
            done.Wait(2000);
            return result;
        }

        static string GetQuery(string path, string key)
        {
            int q = path.IndexOf('?');
            if (q < 0) return null;
            foreach (var pair in path.Substring(q + 1).Split('&'))
            {
                var kv = pair.Split(new[] { '=' }, 2);
                if (kv[0] == key) return kv.Length > 1 ? Uri.UnescapeDataString(kv[1].Replace('+', ' ')) : "";
            }
            return null;
        }
    }
}

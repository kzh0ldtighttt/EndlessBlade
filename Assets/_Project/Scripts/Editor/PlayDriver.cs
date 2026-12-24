using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>재사용 검증 도구: 재련 씬 플레이를 실제 입력 경로(가상 키보드·마우스: WASD 이동, 마우스 시점, E, 클릭, 크랭크)로만 완주한다. 게임 상태는 읽기만 하고 넣지 않는다(speed만 배속).
/// 사용(execute_code): PlayDriver.Run("act tongs 집게; act loan 집기; …") → PlayDriver.Status로 확인, 끝나면 ForgeFlowProbe.EndInput().
/// 명령(; 구분): near T 문구(다가가 조준해 안내에 문구가 뜰 때까지, * = 아무 안내) / act T 문구(near + E + 끝날 때까지) / none T(다가가도 안내가 없고 E가 무시됨) / spam T n(near * 뒤 E n번)
/// / fire 단계 / strike n / grind % / leave / ui 이름 / key K / click T / crosshair T(조립대 시점) / wait 초 / until 단계 / speed 배속 / shot 이름 / say 글 / state / expect 글(state에 있어야 함).
/// 대상 T: tongs hammer loan ore0~2 slot store rack bench storage anvil barrel grind assembly order delivery board lectern part:이름 socket:슬롯번호.
/// 단계마다 Logs/play-steps.log에 먼저 적고 실행한다(PC가 꺼져도 어디였는지 남게). 실패하면 그 자리에서 멈춘다.</summary>
public static class PlayDriver
{
    const float DegreesPerPixel = 0.1f;
    static readonly BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    static readonly Stack<IEnumerator> Stack = new Stack<IEnumerator>();
    static readonly StringBuilder Log = new StringBuilder();
    static int _frame;
    static string _fail;

    public static string Folder = "Logs/PlayDriver";
    public static bool Running => Stack.Count > 0;
    public static string Status { get { var s = (Running ? "실행 중\n" : _fail != null ? "실패: " + _fail + "\n" : "끝\n") + Log; Log.Length = 0; return s; } }

    static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>();
    static WorkMode Work => Find<WorkMode>();
    static OreSet Ores => Find<OreSet>();
    static ForgingController Forging => Find<ForgingController>();
    static PlayerRig Player => Find<PlayerRig>();
    static object Get(object o, string name) { var f = o.GetType().GetField(name, Any); return f != null ? f.GetValue(o) : o.GetType().GetProperty(name, Any).GetValue(o); }
    static string Prompt => ((Text)Get(Find<InteractionHud>(), "prompt")).text;

    public static void Run(string script)
    {
        ForgeFlowProbe.BeginInput();
        Stack.Clear();
        _fail = null;
        Stack.Push(Script(script));
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    public static void Stop() { Stack.Clear(); EditorApplication.update -= Tick; }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) { Stop(); return; }
        if (Time.frameCount == _frame) return;
        _frame = Time.frameCount;
        if (GamePause.IsPaused) { if (_frame % 20 == 0) { Note("일시 정지됨(포커스) → Esc로 재개"); ForgeFlowProbe.Press(Key.Escape); } return; }
        try
        {
            while (Stack.Count > 0)
            {
                var top = Stack.Peek();
                if (!top.MoveNext()) { if (Stack.Count > 0) Stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) { Stack.Push(inner); continue; }
                return;
            }
        }
        catch (Exception e) { Fail(e.GetType().Name + " " + e.Message); }
        ForgeFlowProbe.Hold(Key.W, false);
        EditorApplication.update -= Tick;
    }

    static void Note(string text) => Log.Append(Time.time.ToString("F1")).Append("s ").AppendLine(text);
    static void Step(string text) { File.AppendAllText("Logs/play-steps.log", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text + "\n"); Note(text); }
    static void Fail(string why) { _fail = why; Step("실패: " + why + " | " + State()); Stack.Clear(); }

    static IEnumerator Script(string script)
    {
        foreach (var raw in script.Split(';'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var a = line.Split(new[] { ' ' }, 3);
            string x = a.Length > 1 ? a[1] : "", y = a.Length > 2 ? a[2] : "";
            Step(line);
            switch (a[0])
            {
                case "near": yield return Near(x, y); break;
                case "act": yield return Near(x, y); ForgeFlowProbe.Press(Key.E); yield return Settle(); Note("→ " + Brief()); break;
                case "none": yield return None(x); break;
                case "spam": yield return Near(x, "*"); for (int i = 0; i < int.Parse(y); i++) { ForgeFlowProbe.Press(Key.E); yield return Frames(3); } yield return Settle(); break;
                case "fire": yield return Fire(x); break;
                case "strike": yield return Strike(int.Parse(x)); break;
                case "grind": yield return Grind(int.Parse(x)); break;
                case "leave": yield return Frames(5); ForgeFlowProbe.Press(Key.E); yield return Settle(); if (Work.Working) Fail("작업 모드가 끝나지 않음"); break;
                case "ui": yield return Ui(line.Substring(3)); break;
                case "key": ForgeFlowProbe.Press((Key)Enum.Parse(typeof(Key), x)); yield return Settle(); break;
                case "crosshair": yield return Crosshair(x); break;
                case "click": yield return Crosshair(x); ForgeFlowProbe.Click(new Vector2(Screen.width, Screen.height) * 0.5f); yield return Settle(); break;
                case "wait": yield return Seconds(float.Parse(x)); break;
                case "until": for (float t = Time.time; Forging.Step.ToString() != x;) { if (Time.time - t > 60f) { Fail(x + " 단계가 되지 않음"); yield break; } yield return null; } break;
                case "speed": Time.timeScale = float.Parse(x); break;
                case "shot": Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot(Folder + "/" + x + ".png"); yield return Frames(4); break;
                case "say": break;
                case "state": Note(State()); break;
                case "expect": if (!State().Contains(line.Substring(7))) { Fail("기대와 다름: " + line.Substring(7)); yield break; } Note("확인: " + line.Substring(7)); break;
                default: Fail("모르는 명령 " + a[0]); yield break;
            }
        }
        Step("완료");
    }

    static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
    static IEnumerator Seconds(float s) { for (float t = Time.time; Time.time - t < s;) yield return null; }

    /// <summary>누른 동작이 시작되고 끝날 때까지.</summary>
    static IEnumerator Settle()
    {
        yield return Frames(4);
        int calm = 0;
        for (float t = Time.time; calm < 4;)
        {
            calm = Work.Busy ? 0 : calm + 1;
            if (Time.time - t > 40f) { Fail("동작이 끝나지 않음"); yield break; }
            yield return null;
        }
    }

    // ── 대상 ──
    static WorkStation StationOf(string name)
    {
        switch (name)
        {
            case "slot": case "bench": return Work.Bench;
            case "store": case "storage": return Work.Storage;
            case "rack": return Work.ToolRack;
            case "assembly": return Work.Assembly.Station;
            case "anvil": case "barrel": case "grind": return (WorkStation)Get(Work, name);
            case "lectern": return ((DesignLectern)Get(Work, "lectern")).Station;
            case "order": return (WorkStation)Get(Find<TradeCounter>(), "orderWindow");
            case "delivery": return (WorkStation)Get(Find<TradeCounter>(), "deliveryWindow");
            case "board": return Find<RepairDesk>().Board;
            default: return null;
        }
    }

    static OreView OreOf(string name) => name == "loan" ? (OreView)Get(Ores, "loan") : name.StartsWith("ore") ? Ores[int.Parse(name.Substring(3))] : null;

    /// <summary>바라볼 점.</summary>
    static Vector3 Point(string name)
    {
        if (name == "tongs") return Work.TongsTouch.bounds.center;
        if (name == "hammer") return Work.HammerTouch.bounds.center;
        var ore = OreOf(name);
        if (ore)   // 쥐는 점에서 가장 가까운 판정 상자 안쪽
        {
            var grip = ore.transform.TransformPoint(ore.HoldInner);
            return Vector3.Lerp(ore.Touch.ClosestPoint(grip), ore.Touch.bounds.center, 0.4f);
        }
        if (name == "slot" || name == "store")
        {
            var used = (Transform[])Get(Ores, "_slot");
            foreach (var s in (Transform[])Get(Ores, name == "slot" ? "displaySlots" : "storeSlots")) if (Array.IndexOf(used, s) < 0) return s.position;
            return ((Transform[])Get(Ores, name == "slot" ? "displaySlots" : "storeSlots"))[0].position;
        }
        if (name == "assembly") return Work.Assembly.Cradle.position;
        if (name == "delivery") return ((Transform)Get(Find<TradeCounter>(), "deliveryRest")).position;
        if (name == "rack") return (Work.TongsTouch.bounds.center + StationOf(name).Touch.bounds.center) * 0.5f;
        if (name.StartsWith("part:"))
            foreach (var p in (AssemblyBench.Pick[])Get(Work.Assembly, "picks")) if (p.part.name == name.Substring(5)) return p.touch.bounds.center;
        if (name.StartsWith("socket:"))
        {
            var spec = name.Substring(7).Split(',');   // 슬롯(호스트),번호
            var fit = (SwordAssembly)Get(Work.Assembly, "_fit");
            if (fit.TryGetSocketPose((PartSlot)Enum.Parse(typeof(PartSlot), spec[0]), int.Parse(spec[1]), out var pose)) return pose.position;
        }
        var station = StationOf(name);
        if (!station) throw new ArgumentException("대상 없음 " + name);
        return station.Touch.bounds.center;
    }

    // ── 이동·시점 ──
    static IEnumerator Look(Func<Vector3> at)
    {
        for (int i = 0, good = 0; i < 240 && good < 3; i++)
        {
            var want = Player.GazeAt(at());
            var now = Player.Gaze;
            var err = new Vector2(Mathf.DeltaAngle(now.x, want.x), want.y - now.y);
            if (err.magnitude < 0.15f) { good++; yield return null; continue; }
            good = 0;
            Turn(err * 0.4f);
            yield return null;
        }
    }

    static void Turn(Vector2 degrees)
    {
        var px = Vector2.ClampMagnitude(new Vector2(degrees.x, -degrees.y) / DegreesPerPixel, 150f);
        ForgeFlowProbe.Pointer(new Vector2(Screen.width, Screen.height) * 0.5f, 0, px);
    }

    static float PathLength(Vector3 to, out NavMeshPath path)
    {
        path = new NavMeshPath();
        if (!NavMesh.CalculatePath(Player.transform.position, to, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return float.MaxValue;
        float sum = 0f;
        for (int i = 1; i < path.corners.Length; i++) sum += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        return sum;
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    /// <summary>W를 누른 채 마우스로 방향을 잡아 to까지 걷는다. 막히면 그 자리에서 끝낸다.</summary>
    static IEnumerator Walk(Vector3 to)
    {
        int corner = 1;
        PathLength(to, out var path);
        var last = Player.transform.position;
        float stuck = 0f;
        for (float t = Time.time; Time.time - t < 25f;)
        {
            var feet = Player.transform.position;
            while (corner < path.corners.Length && Flat(feet, path.corners[corner]) < (corner == path.corners.Length - 1 ? 0.09f : 0.15f)) corner++;
            if (corner >= path.corners.Length) break;
            var dir = path.corners[corner] - feet;
            float err = Mathf.DeltaAngle(Player.Gaze.x, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            Turn(new Vector2(err * 0.4f, -Player.Gaze.y * 0.2f));
            ForgeFlowProbe.Hold(Key.W, Mathf.Abs(err) < 12f);
            stuck = Mathf.Abs(err) < 12f && Flat(feet, last) < 0.002f ? stuck + Time.deltaTime : 0f;
            if (stuck > 0.6f) break;
            last = feet;
            yield return null;
        }
        ForgeFlowProbe.Hold(Key.W, false);
        yield return Frames(3);
    }

    /// <summary>target에 손이 닿을 만한 설 자리들(가까운 길 순).</summary>
    static List<Vector3> Spots(string target, float near, float far)
    {
        var at = Point(target);
        var list = new List<KeyValuePair<float, Vector3>>();
        var feet = Player.transform.position;
        if (Flat(feet, at) <= far) list.Add(new KeyValuePair<float, Vector3>(-2f, feet));
        var station = StationOf(target);
        if (station && target != "slot" && target != "store" && NavMesh.SamplePosition(station.Stand.position, out var stand, 0.15f, NavMesh.AllAreas) && PathLength(stand.position, out _) < 100f)
            list.Add(new KeyValuePair<float, Vector3>(-1f, stand.position));
        for (float r = near; r <= far; r += 0.12f)
            for (int i = 0; i < 20; i++)
            {
                var p = new Vector3(at.x, feet.y, at.z) + Quaternion.Euler(0f, i * 18f, 0f) * Vector3.forward * r;
                if (!NavMesh.SamplePosition(p, out var hit, 0.05f, NavMesh.AllAreas)) continue;
                float length = PathLength(hit.position, out _);
                if (length < 100f) list.Add(new KeyValuePair<float, Vector3>(length + r, hit.position));
            }
        list.Sort((p, q) => p.Key.CompareTo(q.Key));
        var spots = new List<Vector3>();
        foreach (var p in list) if (!spots.Exists(s => Flat(s, p.Value) < 0.2f)) spots.Add(p.Value);
        return spots;
    }

    static bool Shows(string text) => text == "*" || text == "" ? Prompt.Length > 0 : Prompt.Contains(text);

    static OreView Aimed() { Find<AimSelector>().Find(out _, out var ore); return ore; }

    static IEnumerator Near(string target, string text)
    {
        var spots = Spots(target, 0.35f, 1.2f);
        for (int i = 0; i < spots.Count && i < 14; i++)
        {
            yield return Walk(spots[i]);
            yield return Look(() => Point(target));
            yield return Frames(3);
            if (Shows(text) && (!OreOf(target) || Aimed() == OreOf(target))) { Note("안내: " + Prompt.Replace("\n", " / ")); yield break; }
        }
        Fail(target + " 앞에서 안내 '" + text + "'가 뜨지 않음(마지막 안내 '" + Prompt + "', 자리 " + spots.Count + ")");
    }

    /// <summary>손이 닿는 자리들에서 조준해도 안내가 없고, E를 눌러도 상태가 그대로인지.</summary>
    static IEnumerator None(string target)
    {
        var spots = Spots(target, 0.35f, 0.85f);
        for (int i = 0; i < spots.Count && i < 5; i++)
        {
            yield return Walk(spots[i]);
            yield return Look(() => Point(target));
            yield return Frames(3);
            if (Prompt.Length > 0) { Fail(target + "에 안내가 뜸: " + Prompt); yield break; }
        }
        string before = Brief();
        ForgeFlowProbe.Press(Key.E);
        yield return Settle();
        if (Brief() != before) Fail("안내 없이 E가 동작함: " + before + " → " + Brief()); else Note("안내 없음, E 무시: " + before);
    }

    // ── 공정 ──
    static IEnumerator Fire(string step)
    {
        var fire = Find<FireZone>().transform;
        Vector3 Center() => fire.position;
        var feet = Player.transform.position;
        var spots = new List<Vector3>();
        for (float r = 0.9f; r <= 1.7f; r += 0.15f)
            for (int i = 0; i < 24; i++)
                if (NavMesh.SamplePosition(new Vector3(fire.position.x, feet.y, fire.position.z) + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * r, out var hit, 0.05f, NavMesh.AllAreas) && PathLength(hit.position, out _) < 100f) spots.Add(hit.position);
        spots.Sort((p, q) => PathLength(p, out _).CompareTo(PathLength(q, out _)));
        for (int i = 0, tried = 0; i < spots.Count && tried < 12; i += 3, tried++)
        {
            yield return Walk(spots[i]);
            for (int yaw = -40; yaw <= 40; yaw += 20)
            {
                var side = Quaternion.Euler(0f, yaw, 0f) * (Center() - Player.transform.position);
                yield return Look(() => Player.transform.position + side);
                yield return Frames(4);
                if (!Forging.InFire) continue;
                Note("불에 닿음");
                for (float t = Time.time; Forging.Step.ToString() != step;)
                {
                    if (Time.time - t > 20f) { Fail("가열해도 " + step + "가 되지 않음"); yield break; }
                    yield return null;
                }
                Note("→ " + Brief());
                yield break;
            }
        }
        Fail("불에 닿는 자리를 찾지 못함");
    }

    static int Hits => Forging.Session.Hits + Forging.Session.TemperHits;

    static IEnumerator Strike(int count)
    {
        for (int n = 0; n < count; n++)
        {
            int before = Hits;
            if (!Work.AtAnvil) { Fail("모루 작업 모드가 아님(" + n + "타 뒤)"); yield break; }
            ForgeFlowProbe.Click(Camera.main.WorldToScreenPoint(Ores.Current.TopCenter));
            yield return Settle();
            if (Hits <= before) { Fail("클릭했지만 타수가 늘지 않음 " + Brief()); yield break; }
        }
        Note("→ " + Brief());
    }

    /// <summary>S로 대고 좌클릭 흔들기로 크랭크를 돌리며 A/D로 칼날을 오가고, 더 오르지 않으면 W로 뒤집는다.</summary>
    static IEnumerator Grind(int percent)
    {
        var station = Find<GrindingStation>();
        var at = new Vector2(Screen.width, Screen.height) * 0.5f;
        int way = 1, turns = 0;
        float mark = Forging.Grind, start = Time.time;
        while (GrindMap.Percent(Forging.Grind) < percent && Work.Grinding)
        {
            if (Time.time - start > 240f) { Fail("연마가 " + percent + "%에 닿지 않음"); break; }
            if (station.ContactU > 0.97f && way > 0 || station.ContactU < 0.03f && way < 0)
            {
                way = -way;
                if (++turns % 2 == 0)
                {
                    if (Forging.Grind - mark < 0.01f)   // 이 면은 다 갈림 → 떼고 뒤집기
                    {
                        Keys();
                        ForgeFlowProbe.Pointer(at, 0, Vector2.zero);
                        yield return Seconds(0.4f);
                        ForgeFlowProbe.Press(Key.W);
                        yield return Seconds(0.8f);
                        Note("뒤집음 " + GrindMap.Percent(Forging.Grind) + "%");
                    }
                    mark = Forging.Grind;
                }
            }
            Keys(Key.S, way > 0 ? Key.A : Key.D);
            ForgeFlowProbe.Pointer(at, 1, new Vector2(0f, (Time.frameCount % 2 == 0 ? 1f : -1f) * 60f));
            yield return null;
        }
        Keys();
        ForgeFlowProbe.Pointer(at, 0, Vector2.zero);
        yield return Settle();
        Note("→ " + Brief());
    }

    static void Keys(params Key[] down)
    {
        foreach (var k in new[] { Key.S, Key.A, Key.D }) if (Array.IndexOf(down, k) < 0) ForgeFlowProbe.Hold(k, false);
        foreach (var k in down) ForgeFlowProbe.Hold(k, true);
    }

    /// <summary>조립대: 마우스로 화면 중앙을 대상에 맞춘다(카메라만 돎).</summary>
    static IEnumerator Crosshair(string target)
    {
        var cam = Camera.main.transform;
        for (int i = 0, good = 0; i < 240 && good < 3; i++)
        {
            var local = Quaternion.LookRotation(Point(target) - cam.position).eulerAngles;
            var err = new Vector2(Mathf.DeltaAngle(cam.eulerAngles.y, local.y), Mathf.DeltaAngle(cam.eulerAngles.x, local.x));
            if (err.magnitude < 0.2f) { good++; yield return null; continue; }
            good = 0;
            Turn(err * 0.4f);
            yield return null;
        }
    }

    static IEnumerator Ui(string name)
    {
        foreach (var g in UnityEngine.Object.FindObjectsByType<Selectable>(FindObjectsSortMode.None))
        {
            if (!AnimationUtility.CalculateTransformPath(g.transform, null).EndsWith(name)) continue;
            var rect = (RectTransform)g.transform;
            var canvas = g.GetComponentInParent<Canvas>().rootCanvas;
            var at = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            ForgeFlowProbe.Pointer(at, 0, Vector2.zero);
            yield return Frames(3);
            ForgeFlowProbe.Click(at);
            yield return Frames(6);
            yield break;
        }
        Fail("UI 없음 " + name);
    }

    // ── 상태 읽기 ──
    static string Parts(OreView ore)
    {
        var fit = ore.GetComponentInChildren<SwordAssembly>(true);
        if (!fit) return "-";
        var list = new List<SwordAssembly.Attachment>();
        fit.CollectAttachments(list);
        return string.Join("+", list.ConvertAll(p => p.def.name + "@" + p.hostDef.slot + p.socket));
    }

    static string Brief()
    {
        var s = Forging.Session;
        var t = Find<TradeCounter>();
        return Ores.Current.name + " " + s.Step + " 열" + s.Heat.ToString("F1") + " 추가타" + s.TemperHits + " 담금질" + s.Durability + " 연마" + GrindMap.Percent(s.Grind) + "% 손[" + Work.Hands + "] 놓인곳=" + (Work.OreAt ? Work.OreAt.name : "-") + " 돈" + t.Purse.Money + " 명성" + t.Purse.Fame;
    }

    public static string State()
    {
        var sb = new StringBuilder(Brief());
        var sessions = (ForgingSession[])Get(Forging, "_sessions");
        var slots = (Transform[])Get(Ores, "_slot");
        for (int i = 0; i < Ores.Count; i++)
        {
            var at = Ores.AtOf(Ores[i]);
            sb.Append("\n  ").Append(Ores[i].name).Append(Ores.IsSold(i) ? " 없음" : " 있음").Append(" 곳=").Append(at ? at.name : "-").Append(" 자리=").Append(slots[i] ? slots[i].name : "-")
              .Append(" ").Append(sessions[i].Step).Append(" 타수").Append(sessions[i].Hits).Append(" 담금질").Append(sessions[i].Durability).Append(" 연마").Append(GrindMap.Percent(sessions[i].Grind)).Append("% 칼날=").Append(Ores[i].Design.name).Append(" 파츠=").Append(Parts(Ores[i]));
        }
        var desk = Find<RepairDesk>();
        var trade = Find<TradeCounter>();
        sb.Append("\n  제작주문=").Append(trade.Order != null ? trade.Order.Need.design.name + " 연마" + trade.Order.Need.minGrind + " 담금질" + trade.Order.Need.minQuench : "없음").Append(" 수리=").Append(desk.Order != null ? desk.Order.job.requestKey : "없음");
        sb.Append("\n  게시판=");
        var offers = (RepairOffer[])Get(desk, "_offers");
        if (offers != null) foreach (var o in offers) sb.Append(o.job.seals).Append(":").Append(o.sword.blade.name).Append("+").Append(string.Join("+", o.sword.parts.ConvertAll(p => p.def.name + "@" + p.host + p.socket))).Append(" | ");
        if (desk.Order != null) sb.Append("\n  맡은구성=").Append(desk.Order.sword.blade.name).Append("+").Append(string.Join("+", desk.Order.sword.parts.ConvertAll(p => p.def.name + "@" + p.host + p.socket)));
        sb.Append("\n  재고=").Append(string.Join(",", Array.ConvertAll((int[])Get(Work.Assembly.Shelf, "_count"), c => c.ToString())));
        return sb.ToString();
    }
}

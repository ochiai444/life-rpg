// 지도 (LifeGame 의 한 부분): 오른쪽 아래 작은 지도와, M 으로 여닫는 동네 전체 지도. 그림은 TownMap 이 그린다.
// 둘 다 위가 북쪽(학교 쪽)이다. 작은 지도는 HUD 안에 있어서 이야기 장면 · 대화 · 미니게임 동안 HUD 와 함께 숨는다.
// 아기 때는 아직 동네에 나가지 않으므로 지도도 없다.
using System.Linq;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.UI;

public partial class LifeGame
{
    const float MiniSize = 236, MiniScale = 3.6f;    // 작은 지도: 가로세로 65 m 쯤 보인다
    const float BigScale = 9.1f;                      // 큰 지도
    static readonly Vector3 HomeDoor = new(-34, 0, -28.4f);

    RectTransform mini, miniSheet, mapRoot, mapBoard, mapSheet;
    MapArrow miniMe, mapMe;
    RectTransform miniHome, miniGoal, mapHome, mapGoal;
    Text mapGoalText, mapHint, schoolName, homeName, miniInside;
    GameObject miniIndoor;
    Texture2D townMap;
    public bool MapOpen => mapRoot && mapRoot.gameObject.activeSelf;

    void BuildMap(Transform ui)
    {
        townMap = TownMap.Draw(townRoot);
        House.FrontDoor(townRoot, new Vector3(HomeDoor.x, 0, -27));
        // ---------- 작은 지도 ----------
        var br = new Vector2(1, 0);
        var cut = new Vector4(26, 26, 26, 26);
        mini = UiKit.Rect(hudRoot, "Mini Map", br, new Vector2(-HudMargin, HudMargin), new Vector2(MiniSize, MiniSize));
        var window = HudFrame.Add(mini, "Window", C, Vector2.zero, new Vector2(MiniSize, MiniSize), cut);
        window.line = 0;
        window.color = Palette.Hex(0x10151F);
        window.gameObject.AddComponent<Mask>();
        miniSheet = Sheet(window.transform, MiniScale);
        miniHome = Pin(window.transform, "🏠", 30);
        miniGoal = Pin(window.transform, "⭐", 34);
        miniMe = Me(window.transform, 34, 78);
        // 집 안: 동네 그림은 어둡게 두고 "집 안" 이라고 적는다
        var indoor = UiKit.Img(window.transform, "Indoor", new Color(0.03f, 0.04f, 0.08f, 0.55f), C, Vector2.zero, new Vector2(MiniSize, MiniSize));
        indoor.raycastTarget = false;
        indoor.transform.SetSiblingIndex(miniSheet.GetSiblingIndex() + 1);
        miniIndoor = indoor.gameObject;
        miniInside = UiKit.Label(window.transform, "Inside", "집 안", 34, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(MiniSize, 44), true);
        miniInside.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
        miniGoal.SetAsLastSibling();   // 별이 글자에 가리지 않게
        var rim = HudFrame.Add(mini, "Rim", C, Vector2.zero, new Vector2(MiniSize, MiniSize), cut);
        rim.color = Color.clear;
        Small(mini, "Key", "<color=#FF8A3A>M</color> 지도", 22, UiKit.Ink, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-6, 30), new Vector2(120, 28))
            .gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);

        // ---------- 큰 지도 ----------
        mapRoot = UiKit.Stretch(ui, "Town Map");
        var dim = UiKit.Img(mapRoot, "Dim", new Color(0.03f, 0.04f, 0.07f, 0.75f), C, Vector2.zero, Vector2.zero);
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.raycastTarget = true;
        var size = TownMap.World.size * BigScale;
        var board = HudFrame.Add(mapRoot, "Board", C, Vector2.zero, size + new Vector2(40, 138), new Vector4(34, 0, 34, 0));
        mapBoard = board.rectTransform;
        UiKit.Label(board.transform, "Title", "동네 지도", 42, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(44, -14), new Vector2(400, 56), true);
        mapHint = Small(board.transform, "Hint", "<color=#FF8A3A>M</color> 닫기", 26, UiKit.Ink, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-32, -18), new Vector2(300, 48));
        var big = UiKit.Rect(board.transform, "Map", C, new Vector2(0, -4), size);
        big.gameObject.AddComponent<RectMask2D>();
        mapSheet = Sheet(big, BigScale);
        foreach (var d in Extras.Districts)
        {
            ColorUtility.TryParseHtmlString(d.Color, out var tint);
            tint.a = 0.1f;
            var area = UiKit.Img(mapSheet, "District", tint, Vector2.zero, new Vector2((float)d.X0 - TownMap.World.xMin, (float)d.Z0 - TownMap.World.yMin) * BigScale, new Vector2((float)(d.X1 - d.X0), (float)(d.Z1 - d.Z0)) * BigScale);
            area.raycastTarget = false;
        }
        foreach (var (key, at) in new[] { (DistrictKey.Plaza, new Vector2(0, -15)), (DistrictKey.School, new Vector2(0, 29)), (DistrictKey.Park, new Vector2(-43, -5)), (DistrictKey.Shops, new Vector2(36, -2)), (DistrictKey.Culture, new Vector2(36, -34)), (DistrictKey.Home, new Vector2(-34, -38)) })
            Name(Extras.DistrictOf(key).Name, at, 36, Color.white, true);
        schoolName = Name("", new Vector2(0, 38), 24, UiKit.Ink, false);
        homeName = Name("우리 집", new Vector2(-34, -22.6f), 24, UiKit.Ink, false);
        foreach (var (text, x, z) in new[] { ("게시판", -5.7f, 8f), ("분수", 0f, -4f), ("농구장", -36f, 17f), ("연못", -44f, -14f), ("매점", 19f, 20f), ("빵집", 30f, 27f), ("카페", 45f, 27f), ("도서관", 40f, -17f), ("작은 운동장", 18.3f, 36.3f), ("테니스장", -42f, 34.5f) })
            Name(text, new Vector2(x, z), 24, UiKit.Ink, false);
        mapHome = Pin(mapSheet, "🏠", 42);
        mapGoal = Pin(mapSheet, "⭐", 46);
        mapMe = Me(mapSheet, 46, 110);
        Small(board.transform, "Legend", "", 24, UiKit.Ink, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(44, 12), new Vector2(460, 40)).text = "<color=#FF6B1A>▲</color> 나 (보는 쪽)      <color=#FFD23F>★</color> 이야기 목표";
        mapGoalText = Small(board.transform, "Goal", "", 24, Palette.Hazard, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(-44, 12), new Vector2(560, 40));
        mapRoot.gameObject.SetActive(false);

        RectTransform Sheet(Transform parent, float scale)
        {
            var img = UiKit.Rect(parent, "Sheet", C, Vector2.zero, TownMap.World.size * scale).gameObject.AddComponent<RawImage>();
            img.texture = townMap;
            img.raycastTarget = false;
            return img.rectTransform;
        }
        RectTransform Pin(Transform parent, string icon, float s)
        {
            var img = UiKit.Rect(parent, "Pin " + icon, C, Vector2.zero, new Vector2(s, s)).gameObject.AddComponent<RawImage>();
            img.texture = IconText.Icon(icon);
            img.raycastTarget = false;
            return img.rectTransform;
        }
        MapArrow Me(Transform parent, float s, float beam)
        {
            var a = UiKit.Rect(parent, "Me", C, Vector2.zero, new Vector2(s, s)).gameObject.AddComponent<MapArrow>();
            a.color = Palette.Sodium;
            a.beam = beam;
            a.raycastTarget = false;
            return a;
        }
        Text Name(string text, Vector2 at, int s, Color c, bool head)
        {
            var box = new Vector2(300, 44);
            var t = head ? UiKit.Label(mapSheet, "Name", text, s, c, TextAnchor.MiddleCenter, C, OnSheet(new Vector3(at.x, 0, at.y), BigScale), box, true)
                : Small(mapSheet, "Name", text, s, c, TextAnchor.MiddleCenter, C, OnSheet(new Vector3(at.x, 0, at.y), BigScale), box);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.03f, 0.04f, 0.08f, 0.9f);
            o.effectDistance = new Vector2(2, -2);
            return t;
        }
    }

    static Vector2 OnSheet(Vector3 p, float scale) => (TownMap.At(p) - new Vector2(0.5f, 0.5f)) * TownMap.World.size * scale;

    /// <summary>지도에서 내가 있는 자리</summary>
    Vector3 MapSpot => Inside ? HomeDoor : player.transform.position;

    /// <summary>이야기가 가리키는 곳: 지금 할 일의 표시 중 가까운 것, 없으면 말을 걸 사람</summary>
    Vector3? StoryTarget()
    {
        if (Inside && StoryNow is { } now) return AtBed(now) ? HomeDoor : TownPoint(now);
        var on = marks.Where(m => m).ToList();
        if (StoryNow != null && on.Count > 0) return on.OrderBy(m => Flat(m.position - player.transform.position)).First().position;
        if (Session.StoryToStart() is not { } e) return null;
        if (e.StartRest) return HomeDoor;
        string npc = Session.Data.Friends[Session.Stage.Key].Id == e.StartNpc ? "stage" : e.StartNpc;
        var who = LifeSpot.All.FirstOrDefault(s => s.key == "friend" && s.npc == npc);
        return who ? who.transform.position : null;
    }

    float arrowYaw, arrowBody, arrowCam;
    Vector3 arrowAt;
    bool arrowLook;

    /// <summary>화살표가 가리킬 쪽: 걸으면 주인공이 가는 쪽, 서서 카메라를 돌리면 카메라가 보는 쪽 (1인칭은 늘 시선). 둘 사이는 부드럽게 돈다</summary>
    float ArrowYaw()
    {
        float body = player.transform.eulerAngles.y, cam = lifeCam.Yaw;
        var at = player.transform.position;
        float gone = Flat(at - arrowAt);
        if (gone > 0.002f || Mathf.Abs(Mathf.DeltaAngle(body, arrowBody)) > 0.05f) arrowLook = false;
        else if (Mathf.Abs(Mathf.DeltaAngle(cam, arrowCam)) > 0.01f) arrowLook = true;
        (arrowBody, arrowCam, arrowAt) = (body, cam, at);
        if (lifeCam.View == CameraView.First) return arrowYaw = cam;
        float want = arrowLook ? cam : body;
        // 순간이동하면 바로 맞춘다
        return arrowYaw = gone > 2 ? want : Mathf.LerpAngle(arrowYaw, want, 1 - Mathf.Exp(-16 * Time.unscaledDeltaTime));
    }

    void UpdateMap()
    {
        bool town = !InHome;
        if (mini.gameObject.activeSelf != town) mini.gameObject.SetActive(town);
        if (!town || (!mini.gameObject.activeInHierarchy && !MapOpen)) return;
        var me = MapSpot;
        var goal = StoryTarget();
        var turn = Quaternion.Euler(0, 0, -ArrowYaw());
        if (mini.gameObject.activeInHierarchy)
        {
            if (miniIndoor.activeSelf != Inside) { miniIndoor.SetActive(Inside); miniInside.gameObject.SetActive(Inside); }
            if (Inside) miniInside.text = Session.InUniversity ? "기숙사 안" : "집 안";
            var at = OnSheet(me, MiniScale);
            miniSheet.anchoredPosition = -at;
            miniMe.rectTransform.localRotation = turn;
            // 이야기 목표가 집이면 두 그림을 양옆으로 벌린다. 나도 거기 있으면 화살표가 들어갈 만큼 더
            float apart = goal is { } g0 && Flat(g0 - HomeDoor) * MiniScale < 30 ? Mathf.Lerp(34, 17, (OnSheet(HomeDoor, MiniScale) - at).magnitude / 40) : 0;
            Show(miniHome, HomeDoor, -apart);
            Show(miniGoal, goal, apart);
            void Show(RectTransform pin, Vector3? p, float aside)
            {
                if (pin.gameObject.activeSelf != p.HasValue) pin.gameObject.SetActive(p.HasValue);
                if (p is not { } w) return;
                // 멀리 있으면 가장자리에 붙여 어느 쪽인지 알려 준다
                var v = OnSheet(w, MiniScale) - at;
                float room = Mathf.Abs(aside), edge = MiniSize / 2 - 24 - room, far = Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y)) / edge;
                if (far > 1) v /= far;
                // 깎인 모서리 안쪽으로
                float over = Mathf.Abs(v.x) + Mathf.Abs(v.y) - (MiniSize - 26 - 40 - room);
                if (over > 0) v -= new Vector2(Mathf.Sign(v.x), Mathf.Sign(v.y)) * over / 2;
                pin.anchoredPosition = v + new Vector2(aside, 0);
                pin.localScale = Vector3.one * (far > 1 ? 0.8f : 1);
            }
        }
        if (!MapOpen) return;
        // 옆으로 아주 넓은 화면에서도 지도판이 잘리지 않게
        var screen = ((RectTransform)canvas.transform).rect.size - new Vector2(24, 24);
        mapBoard.localScale = Vector3.one * Mathf.Min(1, screen.x / mapBoard.sizeDelta.x, screen.y / mapBoard.sizeDelta.y);
        mapMe.rectTransform.anchoredPosition = OnSheet(me, BigScale);
        mapMe.rectTransform.localRotation = turn;
        mapHome.anchoredPosition = OnSheet(HomeDoor, BigScale);
        mapGoal.gameObject.SetActive(goal.HasValue);
        if (goal is { } g) mapGoal.anchoredPosition = OnSheet(g, BigScale) + new Vector2(0, 8 + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3)) * 8);
    }

    /// <summary>M: 동네 전체 지도 열기 · 닫기</summary>
    public void ToggleMap()
    {
        if (MapOpen) { CloseMap(); return; }
        if (State != Mode.Play || Session == null) return;
        if (InHome) { Toast("🏡", "동네 지도", "유치원생이 되면 동네에 나갈 수 있어요", ""); return; }
        State = Mode.Modal;
        schoolName.text = Place;
        homeName.text = Session.InUniversity ? "기숙사" : "우리 집";
        mapGoalText.text = goalNow == null ? "" : "★ " + (StoryNow?.Goal ?? goalNow);
        mapRoot.gameObject.SetActive(true);
        mapRoot.SetAsLastSibling();
        Sfx.I?.Play("open");
        UpdateMap();
    }

    void CloseMap()
    {
        mapRoot.gameObject.SetActive(false);
        Sfx.I?.Play("click");
        if (State == Mode.Modal) State = Mode.Play;
    }
}

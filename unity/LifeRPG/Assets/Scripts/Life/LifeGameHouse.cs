// 집 드나들기 (LifeGame 의 한 부분): 유치원생~고등학생은 "우리 집", 대학생은 기숙사. 방은 LifeHouse 가 만든다.
// 아기 때의 방(InHome)과는 다르다: 그때는 집이 온 세상이고, 여기서는 동네를 켜 둔 채 집 안에 들어가 있는다.
// 이야기 장면 · 시기가 바뀌는 순간에는 저절로 집 밖으로 나온 것으로 친다 (LeaveHouse).
using System.Linq;
using LifeRpg.Core;
using UnityEngine;

public partial class LifeGame
{
    LifeHouse house;
    /// <summary>집(기숙사) 안에 있는 중</summary>
    public bool Inside { get; private set; }

    static readonly Vector3 HomeOut = new(-34, 0.1f, -30.9f);   // 나와서 서는 자리

    LifeHouse House
    {
        get
        {
            if (house) return house;
            house = new GameObject("House").AddComponent<LifeHouse>();
            return house;
        }
    }

    /// <summary>집 안으로 (화면 전환 없이). wake 면 침대 옆에서 일어난다</summary>
    public void EnterHouse(bool wake = false)
    {
        if (InHome || Session == null) return;
        House.Build(Session.Stage.Key, Session.Data.Friends[StageKey.Baby].Id, Session.Save.StorySets.Contains("height-line"));
        House.Show(true);
        House.SetSlot(shownSlot);
        foreach (var s in House.GetComponentsInChildren<LifeSpot>(true))
        {
            s.gameObject.SetActive(true);
            s.label = SpotLabel(s);
        }
        if (House.Mom) npcFigures["mom"] = House.Mom;
        Inside = true;
        Session.Save.Place = "home";
        player.Teleport(wake ? House.Bedside : House.Entry);
        player.transform.rotation = Quaternion.Euler(0, wake ? 200 : 0, 0);
        lifeCam.Snap(Figure.Scale(Session.Stage.Key), wake ? 200 : 0);
        BuildMarks();
    }

    /// <summary>집 밖으로 (화면 전환 없이): 집 앞에 선다. 집 안이 아니면 아무 일도 없다</summary>
    public void LeaveHouse()
    {
        if (!Inside) return;
        Inside = false;
        Session.Save.Place = "";
        npcFigures.Remove("mom");
        foreach (var s in House.GetComponentsInChildren<LifeSpot>(true)) s.gameObject.SetActive(false);
        House.Show(false);
        player.Teleport(HomeOut);
        player.transform.rotation = Quaternion.Euler(0, 180, 0);
        lifeCam.Snap(Figure.Scale(Session.Stage.Key), 180);
        BuildMarks();
    }

    void UseDoor(bool enter)
    {
        Sfx.I?.Play("open");
        StartCoroutine(Fade(() =>
        {
            if (enter) EnterHouse(); else LeaveHouse();
            Persist();
        }, "", null));
    }

    // ---------------- 이야기의 할 일이 집 안팎에 있을 때 ----------------
    /// <summary>집 안 침대에서 하는 단계 (쉬기를 이미 끝냈으면 장면만 남았으니 아니다)</summary>
    bool AtBed(StoryStep step) => !InHome && step.At.Spot == "rest" && !Session.StoryActed(step);

    /// <summary>할 일이 문 너머에 있다: 표시는 문을 가리키고, E 는 문을 여닫는 데 쓴다</summary>
    bool BehindDoor(StoryStep step) => step != null && !InHome && AtBed(step) != Inside;

    /// <summary>문이나 침대를 가리켜야 하면 그 자리, 아니면 null (동네의 자리를 그대로 쓴다)</summary>
    Vector3? HousePoint(StoryStep step)
    {
        if (InHome) return null;
        if (Inside) return HouseSpot(AtBed(step) ? "rest" : "exit");
        return step.At.Spot == "rest" ? HomeDoor : null;
    }

    Vector3? HouseSpot(string key)
    {
        var s = LifeSpot.All.FirstOrDefault(x => x.world == "house" && x.key == key);
        return s ? s.transform.position : null;
    }

    /// <summary>집 안에서는 벽 너머의 것을 쓰거나 이름표를 보지 못한다 (가구보다 높고 문틀보다 낮은 높이로 본다)</summary>
    static bool WallBetween(Vector3 a, Vector3 b)
    {
        a.y = b.y = 2.1f;
        return Physics.Linecast(a, b, ~0, QueryTriggerInteraction.Ignore);
    }
}

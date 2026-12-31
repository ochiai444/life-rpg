// 이야기마다 다른 자리 (LifeGame 의 한 부분): 단계에 따라 누가 어디에 있고, 무엇이 놓여 있고, 어떤 빛인지.
//   PlaceStory  걸어 다닐 때의 모습 (장면이 끝날 때 · 장소가 바뀔 때 · 하루가 넘어갈 때 부른다)
//   StoryPlace  그 단계를 하러 갈 곳
//   StandStory  장면이 시작될 때 주인공이 설 자리와 카메라
// 유치원 「무너진 블록 성」은 LifeGameStory.cs 에 있다.
using LifeRpg.Core;
using UnityEngine;

public partial class LifeGame
{
    /// <summary>이야기가 정한 빛 (0 아침 1 오후 2 저녁). null 이면 지금 시간 그대로</summary>
    int? storyLight;

    void PlaceStory(StoryEvent e, StoryStep step)
    {
        storyLight = null;
        StorySet.Rain(0);
        switch (Session.Stage.Key)
        {
            case StageKey.Kinder: return;
            case StageKey.Elementary: PlaceElementary(e, step); return;
            case StageKey.Middle: PlaceMiddle(e, step); return;
            case StageKey.High: PlaceHigh(e, step); break;
            case StageKey.University: PlaceUniversity(e, step); return;
        }
        StorySet.Dress("");
        StorySet.DismissAll();
        PlaceFriend(null);
    }

    Vector3? StoryPlace(StoryStep step)
    {
        if (step.At.District == "school" && Session.Stage.Key == StageKey.Kinder) return StoryStage.Front;
        if (step.At.Npc != null) return null;
        if (step.At.Near == "door-wall") return StorySet.Home + StoryStage.HeightWall + new Vector3(0, 0, -1.3f);
        switch (Session.Stage.Key)
        {
            // 병원 복도는 걸어서 갈 수 없다: 그 단계에서 그만뒀으면 벤치에서 다시 이어진다
            case StageKey.University when step.At.Near == "bakery-door": return StoryStage.Bakery + new Vector3(-1.6f, 0, -2.6f);
            case StageKey.University when step.At.Near == "crosswalk-west" || (step.At.Near == "corridor" && Session.Save.StoryActive == "epilogue"): return StoryStage.Crossing + new Vector3(0.9f, 0, 0.6f);
            case StageKey.University when step.At.Near is "bench" or "corridor": return StoryStage.Bench + new Vector3(0.4f, 0, -1.9f);
            case StageKey.Elementary: return step.At.District == "school" ? StoryStage.SchoolFriend + Vector3.left * 1.4f : StoryStage.PartyHero + Vector3.right * 0.9f + Vector3.back * 0.8f;
            case StageKey.High when step.At.Near == "crosswalk-west": return StoryStage.Crossing + new Vector3(0.7f, 0, 1.4f);
            case StageKey.High when step.At.Near == "bakery-door": return StoryStage.Eaves + new Vector3(-1.6f, 0, -1.2f);
            case StageKey.Middle when step.At.District == "culture": return StoryStage.FestCenter + new Vector3(0, 0, 3.0f);
        }
        return null;
    }

    /// <summary>끝낸 의뢰가 남긴 것</summary>
    void PlaceQuests()
    {
        StorySet.HeightLine(InHome && Session.Save.StorySets.Contains("height-line"));
    }

    /// <summary>자리를 잡았으면 true, 아니면 보통 방식(마주 서기)으로</summary>
    bool StandStory(StoryStep step, Transform friend)
    {
        if (step.Memory) { StorySet.EnterMemory(step.Id); return true; }
        if (InHome) { if (!StorySet.StandHomeQuest(Session.Save.StoryActive, step.Id, player, friend)) StorySet.FrameHome(player, friend); return true; }
        switch (Session.Stage.Key)
        {
            case StageKey.Elementary: return StandElementary(step, friend);
            case StageKey.Middle: return StandMiddle(step, friend);
            case StageKey.High: return StandHigh(step, friend);
            case StageKey.University: return StandUniversity(step, friend);
        }
        return false;
    }

    /// <summary>장면 동안만 빛을 바꾼다. 바뀔 때는 잠깐 어두워졌다 밝아진다 (시간이 지났다는 뜻)</summary>
    void SceneLight(int slot)
    {
        if (storyLight == slot) return;
        bool jump = Session.C.Turn % Rules.Slots.Length != slot;
        storyLight = slot;
        SyncSlot(false);
        if (!jump) return;
        Story.Dark(1, 0);
        Story.Dark(0, 1.4f);
    }

    void StandAt(Vector3 pos, Vector3 look)
    {
        player.Teleport(pos);
        look -= pos;
        look.y = 0;
        player.transform.rotation = Quaternion.LookRotation(look);
    }

    // ---------------- 초등 「끊어진 밴드」 ----------------
    void PlaceElementary(StoryEvent e, StoryStep step)
    {
        StorySet.DismissAll();
        bool party = e != null && step.At.District == "plaza";
        if (party) StorySet.DressParty(e.StepIndex(step.Id) > 0);
        else StorySet.Dress("");
        // 다음 날 아침에는 학교 앞에 먼저 와 있다
        if (Session.StoryNextDay() is { Id: "elementary-main" }) PlaceFriend(StoryStage.SchoolFriend, StoryStage.SchoolFriend + Vector3.left);
        else PlaceFriend(null);
    }

    bool StandElementary(StoryStep step, Transform friend)
    {
        if (step.At.Npc != null) { SceneLight(2); return false; }   // 할머니: 저녁, 마주 서기
        if (step.At.District == "school")
        {
            StandAt(StoryStage.SchoolFriend + new Vector3(-1.5f, 0.1f, 0), StoryStage.SchoolFriend);
            if (friend) StorySet.Put(friend, StoryStage.SchoolFriend, player.transform.position);
            StorySet.FramePeople(player.transform, friend);
            return true;
        }
        bool rewind = step.Id == "rewind";
        StandAt(rewind ? StoryStage.PartyHero + new Vector3(-0.7f, 0, -0.75f) : StoryStage.PartyHero, StoryStage.PartyTable);
        if (friend)
        {
            StorySet.Put(friend, StoryStage.PartyFriend, StoryStage.PartyHero);
            friend.gameObject.SetActive(!rewind);   // 되감는 저녁에는 모두 돌아갔다
        }
        if (rewind) SceneLight(2);
        StorySet.FrameParty();
        return true;
    }

    // ---------------- 중학 「멈춘 노래」 ----------------
    void PlaceMiddle(StoryEvent e, StoryStep step)
    {
        StorySet.DismissAll();
        const string id = "middle-main";
        bool atStage = e != null && e.Id == id && step.At.District == "culture";
        // 축제가 끝난 날에는 무대가 그대로 있고 지호도 그 옆에 있다
        bool sameDay = e == null && Session.StorySeen(id) && Session.Day <= Session.Save.StorySeen[id];
        if (!atStage && !sameDay) { StorySet.Dress(""); PlaceFriend(null); return; }
        StorySet.DressFest(sameDay || e.StepIndex(step.Id) >= e.StepIndex("mom"));
        PlaceFriend(StoryStage.FestCenter + (sameDay ? new Vector3(-4.7f, 0, 1.6f) : new Vector3(-1.3f, 0, 2.6f)), StoryStage.FestCenter + new Vector3(0, 0, 8));
        // 장면이 무대 위에서 끝나면 무대 앞으로 내려온다
        var from = player.transform.position - StoryStage.FestCenter;
        if (atStage && Mathf.Abs(from.x) < 2.8f && from.z is > -1.5f and < 2.2f) StandAt(StoryStage.FestCenter + new Vector3(0, 0.1f, 3.4f), StoryStage.FestCenter);
    }

    bool StandMiddle(StoryStep step, Transform friend)
    {
        if (step.At.District != "culture") return false;
        bool fest = step.Id is "mom" or "stage" or "back" or "tomorrow";
        StorySet.DressFest(fest);
        if (fest) SceneLight(2);
        StorySet.FillPower = 0.35f;   // 무대 조명이 따로 있다
        switch (step.Id)
        {
            case "mom":
            {
                var mom = StorySet.SeatMom(false);
                StandAt(StoryStage.FestMom + new Vector3(1.3f, 0.1f, -0.1f), StoryStage.FestMom);
                StorySet.Put(friend, StoryStage.FestSinger, StoryStage.FestSinger + Vector3.forward);
                StorySet.Put(mom, StoryStage.FestMom, player.transform.position);
                StorySet.FrameSeats();
                return true;
            }
            case "stage":
                StorySet.SeatMom(true);
                StandAt(StoryStage.FestDrummer, StoryStage.FestDrummer + Vector3.forward);
                StorySet.Put(friend, StoryStage.FestSinger, StoryStage.FestSinger + Vector3.forward);
                break;
            case "back" or "tomorrow":
                if (step.Id == "back") StorySet.Dismiss("mom");
                StandAt(StoryStage.FestSide + new Vector3(0.7f, 0.1f, 0), StoryStage.FestSide + Vector3.left);
                StorySet.Put(friend, StoryStage.FestSide + new Vector3(-0.7f, 0, 0), step.Id == "back" ? StoryStage.FestSide : StoryStage.FestSide + Vector3.left * 3);
                StorySet.FillPower = 1.4f;
                StorySet.FrameFestSide();
                return true;
            default:
                StandAt(StoryStage.FestHero, StoryStage.FestSinger);
                StorySet.Put(friend, StoryStage.FestSinger, StoryStage.FestHero);
                break;
        }
        StorySet.FrameFest();
        return true;
    }

    // ---------------- 고등 「결승 전날」 ----------------
    void PlaceHigh(StoryEvent e, StoryStep step)
    {
        // 되감기를 본 뒤로는 그날 밤이 이어진다
        if (e != null && e.Id == "high-main" && e.StepIndex(step.Id) >= e.StepIndex("night")) storyLight = 2;
        // 처마 밑(벽 바로 앞)에서 장면이 끝나면 길 쪽으로 나와 선다
        if (step != null && step.Id == "ask" && Flat(player.transform.position - StoryStage.Eaves) < 1.5f) StandAt(StoryStage.Eaves + new Vector3(-3.4f, 0, -2.8f), StoryStage.Eaves + new Vector3(-9, 0, -2.8f));
    }

    bool StandHigh(StoryStep step, Transform friend)
    {
        switch (step.Id)
        {
            case "drill":
                StandAt(StoryStage.DrillHero, StoryStage.DrillCoach);
                StorySet.DrillCoachAt(StoryStage.DrillCoach, StoryStage.DrillHero);
                StorySet.FrameDrill();
                return true;
            case "run":
                SceneLight(2);
                StandAt(StoryStage.RunFrom, StoryStage.RunFrom + new Vector3(3, 0, 1.5f));
                StorySet.FillPower = 2;   // 흑백 화면은 어두워서 얼굴이 보이게 더 밝힌다
                StorySet.FrameRun();
                return true;
            case "night":
                SceneLight(2);
                StorySet.DressCrossing();
                StorySet.Rain(0.7f);
                if (friend) friend.gameObject.SetActive(false);
                StandAt(StoryStage.Crossing, StoryStage.Crossing + new Vector3(1.2f, 0, -2));
                StorySet.FrameCrossing();
                return true;
            case "rice":
                SceneLight(2);
                StorySet.ClearEaves();
                StorySet.Rain(0.5f);
                StandAt(StoryStage.Eaves, StoryStage.Eaves + Vector3.right);
                if (friend) { StorySet.Put(friend, StoryStage.Eaves + new Vector3(1.4f, -0.1f, 0), StoryStage.Eaves); StorySet.FoldUmbrella(); }
                StorySet.FrameEaves();
                return true;
            case "ask" or "tomorrow": SceneLight(2); return false;
        }
        return false;
    }

    // ---------------- 대학 「벤치에서 묻다」 ----------------
    void PlaceUniversity(StoryEvent e, StoryStep step)
    {
        StorySet.DismissAll();
        StorySet.DressBench();
        // 해 질 무렵에 만나기로 한 뒤로는 저녁 (대학생의 하루에는 저녁이 따로 없다)
        if (e != null && e.Id == "university-main" && e.StepIndex(step.Id) >= e.StepIndex("bench")) storyLight = 2;
        // 에필로그의 비 오는 밤: 기숙사를 나선 뒤로 빵집에 돌아올 때까지
        if (e != null && e.Id == "epilogue" && e.StepIndex(step.Id) is var at && at >= e.StepIndex("oven") && at < e.StepIndex("dawn")) { storyLight = 2; StorySet.Rain(0.4f); }
        PlaceFriend(null);
        if (PlaceEpilogue(e, step)) return;
        // 장면이 병원 복도나 벤치 위에서 끝나면 벤치 앞으로
        var p = player.transform.position;
        if (p.x > StorySet.Home.x - 20 || Flat(p - StoryStage.Bench) < 1.1f) StandAt(StoryStage.Bench + new Vector3(0.4f, 0.1f, -3), StoryStage.Bench);
    }

    /// <summary>에필로그: 장면이 끝난 자리에서 다음 할 일이 있는 쪽으로 나와 선다</summary>
    bool PlaceEpilogue(StoryEvent e, StoryStep step)
    {
        if (e == null || e.Id != "epilogue") return false;
        var p = player.transform.position;
        if (step.Id is "night" or "oven" && p.x > StorySet.Home.x - 20) StandAt(new Vector3(-34, 0.1f, -32.4f), new Vector3(-20, 0, -36));
        else if (step.At.Near is "crosswalk-west" or "corridor" && p.x > StorySet.Home.x - 20) StandAt(StoryStage.Crossing + new Vector3(0.9f, 0, -1.4f), StoryStage.Crossing);
        else if (Flat(p - StoryStage.Bakery) < 5.5f) StandAt(StoryStage.Bakery + new Vector3(-3.2f, 0.1f, -3.6f), StoryStage.Bakery + (step.At.Near == "bakery-door" ? Vector3.zero : new Vector3(-20, 0, -8)));
        return true;
    }

    bool StandEpilogue(StoryStep step)
    {
        switch (step.Id)
        {
            case "night": SceneLight(2); StorySet.EnterDorm(player); return true;
            case "oven" or "door": SceneLight(2); StorySet.Rain(0.6f); StorySet.BakeNight(player, step.Id == "door"); return true;
            case "rain": SceneLight(2); StorySet.Rain(0.8f); StorySet.RainyCrossing(player); return true;
            case "corridor" or "band":
                if (!StorySet.InCorridor) { Story.Dark(1, 0); Story.Dark(0, 1.4f); }
                SceneLight(2);
                StorySet.Rain(0);
                StorySet.EnterCorridor();
                StorySet.DawnCorridor(player, step.Id == "band");
                return true;
            case "dawn":
                Story.Dark(1, 0); Story.Dark(0, 1.6f);
                storyLight = 0; SyncSlot(false);
                StorySet.LeaveCorridor();
                StorySet.BakeMorning(player);
                return true;
        }
        return false;
    }

    bool StandUniversity(StoryStep step, Transform friend)
    {
        if (Session.Save.StoryActive == "epilogue") return StandEpilogue(step);
        switch (step.Id)
        {
            case "bench":
                SceneLight(2);
                StorySet.BenchGrandma();
                StandAt(StoryStage.Bench + new Vector3(-3.1f, 0.1f, -1.2f), StoryStage.Bench);
                StorySet.FrameBench();
                return true;
            case "corridor" or "fit":
                // 막다른 하얀 복도: 장소가 바뀌는 동안 어두워졌다 밝아진다
                if (!StorySet.InCorridor) { Story.Dark(1, 0); Story.Dark(0, 1.4f); }
                SceneLight(2);
                StorySet.EnterCorridor();
                StorySet.SeatPair(player);
                return true;
            case "letter" or "tomorrow":
                if (StorySet.InCorridor) { Story.Dark(1, 0); Story.Dark(0, 1.4f); }
                SceneLight(2);
                StorySet.LeaveCorridor();
                StorySet.BenchEvening(player, step.Id == "tomorrow");
                StorySet.FrameBench();
                return true;
        }
        return false;
    }
}

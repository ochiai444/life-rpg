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
        switch (Session.Stage.Key)
        {
            case StageKey.Kinder: return;
            case StageKey.Elementary: PlaceElementary(e, step); return;
        }
        StorySet.Dress("");
        StorySet.DismissAll();
        PlaceFriend(null);
    }

    Vector3? StoryPlace(StoryStep step)
    {
        if (step.At.District == "school" && Session.Stage.Key == StageKey.Kinder) return StoryStage.Front;
        if (step.At.Npc != null) return null;
        switch (Session.Stage.Key)
        {
            case StageKey.Elementary: return step.At.District == "school" ? StoryStage.SchoolFriend + Vector3.left * 1.4f : StoryStage.PartyHero + Vector3.right * 0.9f + Vector3.back * 0.8f;
        }
        return null;
    }

    /// <summary>자리를 잡았으면 true, 아니면 보통 방식(마주 서기)으로</summary>
    bool StandStory(StoryStep step, Transform friend)
    {
        if (step.Memory) { StorySet.EnterMemory(step.Id); return true; }
        if (InHome) { StorySet.FrameHome(player, friend); return true; }
        switch (Session.Stage.Key)
        {
            case StageKey.Elementary: return StandElementary(step, friend);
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
}

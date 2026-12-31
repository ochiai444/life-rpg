// 본편 줄거리를 바로 해 보기 (에디터 Play 모드에서만):
//   unity command editor.playmode start --project-path <이 프로젝트>
//   unity command script run --project-path <이 프로젝트> --file AgentScripts/TryStory.cs --entry TryStory.Go --args '["elementary-main"]'
// 그 시기 새 판을 시작해 말을 걸 사람 앞으로 옮긴다. Game 창을 한 번 누르고 E → 시작하기.
//   인자: 이벤트(baby-main kinder-main …), 단계(그 단계부터. next 는 다음 날, end 는 시기 끝 바로 앞), 모습(male-a, female-b …)
//   --args '["kinder-main","fall","female-b"]'
// 본편 저장(save.json)은 건드리지 않는다: 이 판은 프로젝트의 Temp/TryStory 에만 저장된다 (Play 를 껐다 켜면 원래 저장으로 돌아간다).
using System.Threading.Tasks;
using UnityEngine;

public static class TryStory
{
    public static async Task<string> Go(string id = "kinder-main", string step = "", string look = "male-a")
    {
        if (!Application.isPlaying) return "Play 모드에서 실행하세요: unity command editor.playmode start";
        return await StoryTrial.Go(id, step, look, System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Temp/TryStory")));
    }
}

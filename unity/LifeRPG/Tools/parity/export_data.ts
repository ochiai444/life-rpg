// 웹판 코어의 데이터(대사·주민·상점)를 Unity 데이터 파일로 내보낸다. 웹판 파일은 읽기만 한다.
// 실행: node run.mjs export_data.ts
import { writeFileSync } from "node:fs";
import * as X from "../../../../web/src/core/extras";
import { TALKS, SPELLING } from "../../../../web/src/core/minigames";

const out = "../../Assets/Resources/Data/";
const save = (name: string, data: unknown) => writeFileSync(out + name, JSON.stringify(data, null, 2) + "\n");

// 웹은 -z 가 앞, Unity 는 +z 가 앞 → z 를 뒤집는다
const flip = ([x, z]: [number, number]) => [x, z === 0 ? 0 : -z];

const FACES: Record<string, string> = { mom: "👩", minjun: "👦", seoyeon: "👧", jiho: "🧑", yuna: "👩‍🎓", doyun: "🧑‍🎓" };
save("dialogue.json", {
  _comment: "대사 데이터. friends: 단계마다의 친구와 하트 단계(0~3, 4~6, 7~9, 10)별 대사. talks: 사회성 대화 문제(점수 2/1/0). spelling: 받아쓰기.",
  friends: Object.fromEntries(Object.entries(X.FRIENDS).map(([stage, f]) => [stage, { ...f, face: FACES[f.id] ?? "🙂" }])),
  talks: TALKS.map((t) => ({ question: t.question, answers: t.answers.map(([text, score]) => ({ text, score })) })),
  spelling: SPELLING,
  stageTexts: {
    kinder: "말도 잘하고 뛰어다닐 수도 있어요.\n이제 동네 유치원에 다녀요!",
    elementary: "책가방을 메고 학교에 가요.\n친구도 공부도 새로운 것투성이!",
    middle: "조금은 어른이 된 기분.\n동아리와 시험, 사춘기가 기다려요.",
    high: "꿈을 향한 마지막 3년!\n지금의 스탯이 진학할 대학을 정해요.",
  },
  waves: {
    mine: ["안녕!", "반가워!", "하이~", "좋은 하루!"],
    replies: ["안녕~", "오, 안녕!", "반가워요!", "👋"],
    residents: { grandma: "아이고, 그래 안녕~", coach: "좋아, 힘차게!", baker: "어서 와라!" },
    other: "👋 안녕!",
  },
  cat: ["야옹~", "골골골…", "냐아❤", "미야옹!"],
});

save("residents.json", {
  _comment: "동네 사람들. pos 는 Unity 좌표 (웹 좌표의 z 를 뒤집은 값). stories 는 그 하트에 처음 닿을 때 들려주는 이야기.",
  storyHearts: X.STORY_HEARTS,
  residents: X.RESIDENTS.map((r) => ({ ...r, pos: flip(r.pos) })),
});

save("shop.json", {
  _comment: "상점 물건. relief: 먹으면 줄어드는 피로.",
  items: X.SHOP_ITEMS.map((i) => ({ ...i, ...(X.FATIGUE_RELIEF[i.key] ? { relief: X.FATIGUE_RELIEF[i.key] } : {}) })),
});
console.log("data written");

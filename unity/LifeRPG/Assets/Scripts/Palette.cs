// 아트 바이블 — "나이트 리그"
// 스타일: 밤의 길거리 농구장. 어두운 아스팔트 위에 나트륨 가로등과 네온이 빛나는 블록 동네.
// 팔레트: 아래 색만 쓴다 (docs/design/CONCEPT.md 와 같은 값). 강조는 나트륨 오렌지 하나에 몰아준다.
using UnityEngine;

public static class Palette
{
    public static readonly Color Asphalt = Hex(0x1E232B);
    public static readonly Color Asphalt2 = Hex(0x262C36);
    public static readonly Color Concrete = Hex(0x39414D);
    public static readonly Color Line = Hex(0x4B5563);
    public static readonly Color Sodium = Hex(0xFF6B1A);
    public static readonly Color Court = Hex(0x1F5EFF);
    public static readonly Color Chalk = Hex(0xEDEBE4);
    public static readonly Color ChalkSoft = Hex(0xA9ADB4);
    public static readonly Color Hazard = Hex(0xFFD23F);

    public static readonly Color Intel = Hex(0x3D7BFF);
    public static readonly Color Strength = Hex(0xFF3B3B);
    public static readonly Color Sense = Hex(0xB45CFF);
    public static readonly Color Social = Hex(0x1FD18B);

    public static Color Hex(int rgb, float a = 1f) =>
        new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

    public static Color Of(SeasonStat s) => s switch
    {
        SeasonStat.Intel => Intel,
        SeasonStat.Strength => Strength,
        SeasonStat.Sense => Sense,
        SeasonStat.Social => Social,
        _ => Sodium,
    };
}

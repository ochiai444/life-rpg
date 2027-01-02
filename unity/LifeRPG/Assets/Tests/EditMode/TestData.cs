using System.IO;
using LifeRpg.Core;
using UnityEngine;

namespace LifeRpg.Tests
{
    /// <summary>테스트에서 데이터 파일과 기준값 파일을 읽는다</summary>
    public static class TestData
    {
        static GameData data;
        static object parity;

        public static string DataFolder => Path.Combine(Application.dataPath, "Resources", "Data");
        public static string FixtureFolder => Path.Combine(Application.dataPath, "Tests", "EditMode", "Fixtures");

        public static GameData Load()
        {
            data ??= GameData.FromFolder(DataFolder);
            GameData.Current = data;
            FreeThrowConfig.Current ??= FreeThrowConfig.FromJson(File.ReadAllText(Path.Combine(DataFolder, "freethrow.json")));
            SportsConfig.Current ??= SportsConfig.FromJson(File.ReadAllText(Path.Combine(DataFolder, "sports.json")));
            return data;
        }

        public static object Parity => parity ??= MiniJson.Parse(File.ReadAllText(Path.Combine(FixtureFolder, "parity.json")));

        public static Character WithXp(int xp, int intel = 0, int strength = 0, int sense = 0, int social = 0)
        {
            var c = Rules.NewCharacter();
            c.Xp = xp;
            c.Stats = new[] { intel, strength, sense, social };
            return c;
        }
    }
}

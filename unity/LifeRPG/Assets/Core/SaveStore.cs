// 저장 파일 읽기·쓰기. 폴더는 밖에서 받는다 (Unity 는 Application.persistentDataPath).
//
// 쓰기: save.json.tmp 에 끝까지 쓰고 디스크에 내린(Flush(true)) 뒤, File.Replace 로 save.json 과 바꾼다.
//       이전 save.json 은 save.json.bak 으로 남는다. 쓰다가 꺼지면 .tmp 만 깨지고 save.json 은 그대로다.
// 읽기: save.json → 안 되면 save.json.bak. 둘 다 깨졌으면 새 판으로 시작하고, 깨진 파일은 .broken-날짜 로 옮겨 둔다.
using System;
using System.IO;
using System.Text;

namespace LifeRpg.Core
{
    public enum LoadStatus
    {
        /// <summary>저장이 없어서 빈 저장을 만들었다</summary>
        NoSave,
        Ok,
        /// <summary>본 파일이 깨져서 백업에서 읽었다</summary>
        FromBackup,
        /// <summary>본 파일과 백업이 모두 깨져서 빈 저장으로 시작했다</summary>
        Corrupt,
        /// <summary>더 새 버전 게임의 저장이라 읽지 않았다 (파일은 건드리지 않음)</summary>
        TooNew,
    }

    public sealed class LoadResult
    {
        public SaveData Data;
        public LoadStatus Status;
        public string Message = "";
        /// <summary>TooNew 일 때 덮어쓰면 안 된다</summary>
        public bool CanWrite => Status != LoadStatus.TooNew;
    }

    public sealed class SaveStore
    {
        public const string FileName = "save.json";
        public readonly string Folder;
        public string PathMain => Path.Combine(Folder, FileName);
        public string PathTmp => PathMain + ".tmp";
        public string PathBak => PathMain + ".bak";
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public SaveStore(string folder) { Folder = folder; }

        public bool Exists => File.Exists(PathMain) || File.Exists(PathBak);

        public LoadResult Load()
        {
            bool mainExists = File.Exists(PathMain), bakExists = File.Exists(PathBak);
            if (!mainExists && !bakExists) return new LoadResult { Data = SaveData.Empty(), Status = LoadStatus.NoSave };
            string mainError = null;
            if (mainExists)
            {
                try { return new LoadResult { Data = SaveData.FromJson(File.ReadAllText(PathMain, Utf8)), Status = LoadStatus.Ok }; }
                catch (SaveData.TooNewException e) { return new LoadResult { Data = SaveData.Empty(), Status = LoadStatus.TooNew, Message = e.Message }; }
                catch (Exception e) when (e is MiniJson.JsonException || e is IOException || e is UnauthorizedAccessException || e is FormatException || e is InvalidCastException)
                {
                    mainError = e.Message;
                }
            }
            if (bakExists)
            {
                try
                {
                    var data = SaveData.FromJson(File.ReadAllText(PathBak, Utf8));
                    if (mainExists) Quarantine(PathMain);
                    return new LoadResult { Data = data, Status = LoadStatus.FromBackup, Message = "저장 파일이 깨져서 바로 전 저장(백업)을 불러왔어요." };
                }
                catch (SaveData.TooNewException e) { return new LoadResult { Data = SaveData.Empty(), Status = LoadStatus.TooNew, Message = e.Message }; }
                catch (Exception e) when (e is MiniJson.JsonException || e is IOException || e is UnauthorizedAccessException || e is FormatException || e is InvalidCastException)
                {
                    mainError ??= e.Message;
                }
            }
            if (mainExists) Quarantine(PathMain);
            if (bakExists) Quarantine(PathBak);
            return new LoadResult { Data = SaveData.Empty(), Status = LoadStatus.Corrupt, Message = $"저장 파일이 깨져서 읽을 수 없었어요. 새로 시작합니다. ({mainError})" };
        }

        /// <summary>원자적으로 쓴다. 실패하면 예외 (기존 저장은 그대로)</summary>
        public void Save(SaveData data)
        {
            Directory.CreateDirectory(Folder);
            data.Version = SaveData.CurrentVersion;
            data.Meta.SavedAt = SaveData.Now();
            if (string.IsNullOrEmpty(data.Meta.CreatedAt)) data.Meta.CreatedAt = data.Meta.SavedAt;
            var bytes = Utf8.GetBytes(data.ToJson(true));
            using (var fs = new FileStream(PathTmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true); // OS 버퍼까지 디스크에 내린다
            }
            if (File.Exists(PathMain))
            {
                File.Replace(PathTmp, PathMain, PathBak, true);
            }
            else
            {
                File.Move(PathTmp, PathMain);
            }
        }

        /// <summary>실패해도 게임은 계속한다 (웹판 store 와 같음). 실패 이유를 돌려준다</summary>
        public string TrySave(SaveData data)
        {
            try
            {
                Save(data);
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return e.Message;
            }
        }

        void Quarantine(string path)
        {
            try { File.Move(path, path + ".broken-" + DateTime.Now.ToString("yyyyMMddHHmmss")); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        public void DeleteAll()
        {
            foreach (var p in new[] { PathMain, PathTmp, PathBak }) if (File.Exists(p)) File.Delete(p);
        }
    }
}

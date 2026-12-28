"""설치용 exe의 시작점 (PyInstaller). `LIFE RPG.exe --grades` 로 성적 관리 창만 열 수도 있다.

창 모드 exe에는 콘솔이 없으므로, 예기치 못한 오류는 저장 폴더의 error.log에 적고 알림 창으로 알려 준다.
"""
import multiprocessing
import traceback


def report(exc: BaseException) -> None:
    from life_rpg.paths import data_dir
    log = data_dir() / "error.log"
    try:
        log.parent.mkdir(parents=True, exist_ok=True)
        log.write_text("".join(traceback.format_exception(exc)), encoding="utf-8")
    except OSError:
        pass
    try:
        import tkinter
        from tkinter import messagebox
        root = tkinter.Tk()
        root.withdraw()
        messagebox.showerror("LIFE RPG", f"오류가 나서 게임을 끝냅니다.\n\n{exc}\n\n자세한 내용: {log}")
        root.destroy()
    except Exception:
        pass


if __name__ == "__main__":
    multiprocessing.freeze_support()
    try:
        from life_rpg import main
        main()
    except SystemExit:
        raise
    except BaseException as e:      # noqa: BLE001 - 무엇이든 기록하고 알린다
        report(e)
        raise SystemExit(1)

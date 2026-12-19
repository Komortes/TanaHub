"""Exercise a packaged TanaHub through its desktop controls and real file dialogs."""

import json
import os
import sqlite3
import subprocess
import time
import zipfile
from contextlib import closing, contextmanager, suppress
from pathlib import Path
from tempfile import TemporaryDirectory


def wait(description, check, timeout=25):
    deadline = time.monotonic() + timeout
    while True:
        result = check()
        if result:
            return result
        if time.monotonic() >= deadline:
            raise TimeoutError(description)
        time.sleep(0.15)


def query(path, sql):
    with closing(sqlite3.connect(path.as_uri() + "?mode=ro", uri=True, timeout=2)) as db:
        return db.execute(sql).fetchall()


def saved(profile, page, zoom=125, spread=True):
    last = None

    def matches():
        nonlocal last
        path = profile / "reader.db"
        if not path.exists():
            return False
        try:
            rows = query(path, "SELECT bookmark FROM LocalBookmarks")
        except sqlite3.OperationalError as error:
            if "no such table" in str(error):
                return False
            raise
        if not rows:
            return False
        ((raw,),) = rows
        mark = json.loads(raw)
        view = mark["View"]
        last = (mark["Page"], mark["PageCount"], view["Layout"], view["RightToLeft"], view["Zoom"])
        return last == (page, 7, "spread" if spread else "scroll", spread, zoom)

    try:
        wait(f"Saving page {page}", matches)
    finally:
        print("Saved page, total, layout, direction and zoom:", last, flush=True)


@contextmanager
def launch(command, desktop, folder):
    env = dict(os.environ, TANAHUB_DATA_DIRECTORY=str(folder / "profile"),
               WEBVIEW2_USER_DATA_FOLDER=str(folder / "webview"),
               XDG_DATA_HOME=str(folder / "data"), XDG_CACHE_HOME=str(folder / "cache"),
               XDG_CONFIG_HOME=str(folder / "config"))
    process = subprocess.Popen(command, env=env)
    app = desktop(process)
    try:
        app.ready("Open CBZ")
        yield app
        app.close()
        code = process.wait(timeout=20)
        if code != 0:
            raise RuntimeError(f"TanaHub exited with {code}")
    except Exception:
        with suppress(Exception):  # Keep the original error if the window already closed.
            app.diagnose()
        raise
    finally:
        if process.poll() is None:
            process.kill()
            process.wait(timeout=10)


def exercise(command, desktop):
    with TemporaryDirectory(prefix="tanahub-smoke-") as tmp:
        folder = Path(tmp).resolve()
        profile = folder / "profile"
        broken = folder / "broken.cbz"
        broken.write_bytes(b"Not a ZIP file")
        book = folder / "Том 01.cbz"
        renamed = folder / "Moved comic.cbz"
        icons = Path(__file__).resolve().parents[2] / "src/TanaHub.Client/src-tauri/icons"
        with zipfile.ZipFile(book, "w") as archive:
            for page in [1, 10, 2, 3, 4, 5, 6]:
                archive.write(icons / ("128x128.png" if page % 2 else "32x32.png"), f"{page}.png")

        with launch(command, desktop, folder) as app:
            app.click("Open CBZ")
            app.pick(None)
            app.click("Open CBZ")
            app.pick(broken)
            app.click("Choose another file")
            app.pick(book)
            saved(profile, 1, 100, False)
            app.click("Reader settings")
            app.click("Two pages")
            app.click("Right to left")
            app.click("Close reader settings")
            app.click("Zoom in")
            saved(profile, 1)
            app.click("Next page")
            saved(profile, 2)
            app.click("Next page")
            saved(profile, 4)
            app.click("Hide controls")
            app.click("Show controls")
            app.click("Back to library")
            app.ready("Open CBZ")

        book.rename(renamed)
        with launch(command, desktop, folder) as app:
            app.click("Open CBZ")
            app.pick(renamed)
            app.ready("125%, reset zoom")
            # A previously written SQLite row alone cannot prove the UI restored the spread.
            app.click("Next page")
            saved(profile, 6)
            app.click("Previous page")
            saved(profile, 4)
            app.click("Back to library")
            app.ready("Open CBZ")

        for name in ["library.db", "reader.db"]:
            if query(profile / name, "PRAGMA integrity_check") != [("ok",)]:
                raise RuntimeError(f"Integrity check failed for {name}")
        if query(profile / "library.db", "SELECT COUNT(*) FROM LibraryEntries") != [(0,)]:
            raise RuntimeError("Opening a comic changed the library")
        print("Passed native picker cancellation, bad archive recovery, spreads, zoom, "
              "focus mode, rename, restart, resume and library integrity.")

"""Exercise a packaged TanaHub through its desktop controls and real file dialogs."""

import csv
import json
import os
import shutil
import sqlite3
import subprocess
import time
import zipfile
from contextlib import closing, contextmanager, suppress
from pathlib import Path
from tempfile import mkdtemp
from xml.etree import ElementTree


def wait(description, check, timeout=25):
    deadline = time.monotonic() + timeout
    while True:
        result = check()
        if result:
            return result
        if time.monotonic() >= deadline:
            raise TimeoutError(description)
        time.sleep(0.15)


@contextmanager
def workspace(**options):
    folder = Path(mkdtemp(prefix="tanahub-smoke-", **options)).resolve()
    try:
        yield folder
    finally:
        # WebView2 can briefly hold, rename or delete files after the client
        # exits. Python 3.12 also reports entries removed during rmtree.
        deadline = time.monotonic() + 15
        while True:
            try:
                shutil.rmtree(folder)
                break
            except OSError as error:
                if getattr(error, "winerror", None) not in (2, 3, 5, 32, 145) or time.monotonic() >= deadline:
                    raise
                if isinstance(error, FileNotFoundError) and not folder.exists():
                    break
                time.sleep(0.2)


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
def launch(command, desktop, folder, *, first_control="Open CBZ", restarting=False, use_default=False):
    env = dict(os.environ, WEBVIEW2_USER_DATA_FOLDER=str(folder / "webview"),
               XDG_DATA_HOME=str(folder / "data"), XDG_CACHE_HOME=str(folder / "cache"),
               XDG_CONFIG_HOME=str(folder / "config"))
    if use_default:
        env.pop("TANAHUB_DATA_DIRECTORY", None)
    else:
        env["TANAHUB_DATA_DIRECTORY"] = str(folder / "profile")
    # After an in-app update, attach to the window opened by the installer.
    process = subprocess.Popen(command, env=env) if command else None
    app = desktop(process)
    try:
        app.ready(first_control)
        yield app
        if not restarting:
            app.close()
        if process:
            code = process.wait(timeout=90 if restarting else 20)
            if code != 0:
                raise RuntimeError(f"TanaHub exited with {code}")
    except Exception:
        with suppress(Exception):  # Keep the original error if the window already closed.
            app.diagnose()
        if not process:
            with suppress(Exception):
                app.close()
        raise
    finally:
        if process and process.poll() is None:
            with suppress(Exception):
                app.close()
                process.wait(timeout=10)
            if process.poll() is None:
                process.kill()
                process.wait(timeout=10)


def import_library(app, folder, database):
    source = folder / "Список 01.xml"
    source.write_text(
        "<myanimelist><manga><manga_mangadb_id>990015</manga_mangadb_id>"
        "<manga_title>Звёзды, 1</manga_title><manga_chapters>24</manga_chapters>"
        "<my_read_chapters>4</my_read_chapters><my_score>8</my_score>"
        "<my_status>Reading</my_status></manga></myanimelist>", encoding="utf-8")
    app.click("Settings")
    app.click("Import MAL XML")
    app.pick(source, "import")
    app.click("Import 1 title")
    wait("Importing the library", lambda: query(database, "SELECT COUNT(*) FROM LibraryEntries") == [(1,)])
    app.ready("Export CSV")


def check_exports(app, folder):
    app.click("Export CSV")
    app.pick(None, "export")
    for label, ext in [("Export CSV", "csv"), ("Export MAL XML", "xml")]:
        target = folder / f"Export 01.{ext}"
        app.click(label)
        app.pick(target, "export")
        wait(f"Writing {ext}", lambda: target.is_file() and target.stat().st_size)
    with (folder / "Export 01.csv").open(encoding="utf-8-sig", newline="") as file:
        row, = csv.DictReader(file)
    manga = ElementTree.parse(folder / "Export 01.xml").find("manga")
    for column, tag, value in [("Title", "manga_title", "Звёзды, 1"),
                               ("Progress", "my_read_chapters", "4"), ("Score", "my_score", "8")]:
        if row[column] != value or manga is None or manga.findtext(tag) != value:
            raise RuntimeError(f"Incorrect {column} after native import and export")
    print("Passed MAL import, export cancellation and CSV/XML content checks.")


def before_upgrade(command, desktop, folder, *, in_app, default_profile=None):
    database = (default_profile or folder / "profile") / "library.db"
    with launch(command, desktop, folder, first_control="Settings", restarting=in_app,
                use_default=default_profile is not None) as app:
        import_library(app, folder, database)
        entries = query(database, "SELECT * FROM LibraryEntries")
        (folder / "before.json").write_text(json.dumps(entries), encoding="utf-8")
        if in_app:
            # Use Settings after import. Opening Home starts new library
            # queries that can legitimately block a fast local update.
            app.click("Download update")
            app.click("Install and restart")


def after_upgrade(command, desktop, folder, default_profile=None):
    with launch(command, desktop, folder, use_default=default_profile is not None) as app:
        app.click("Settings")
        check_exports(app, folder)
    database = (default_profile or folder / "profile") / "library.db"
    entries = query(database, "SELECT * FROM LibraryEntries")
    if json.dumps(entries) != (folder / "before.json").read_text(encoding="utf-8"):
        raise RuntimeError("The library changed during the upgrade")
    if query(database, "PRAGMA integrity_check") != [("ok",)]:
        raise RuntimeError("Library integrity check failed after the upgrade")
    print("Upgrade preserved the entire library row, CSV and MAL XML values and database integrity.")


def in_app_upgrade(command, desktop, default_profile=None):
    with workspace() as folder:
        before_upgrade(command, desktop, folder, in_app=True, default_profile=default_profile)
        after_upgrade(None, desktop, folder, default_profile)


def exercise(command, desktop):
    with workspace() as folder:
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
            # Inspect the two decoded images, including their on-screen order.
            right, left = app.page_x(4), app.page_x(5)
            if right <= left:
                raise RuntimeError(f"Expected page 4 ({right}) to the right of page 5 ({left})")
            print("Restored right-to-left spread, page 4 and 5 x positions:", right, left)
            # A previously written SQLite row alone cannot prove the UI restored the spread.
            app.click("Next page")
            saved(profile, 6)
            app.click("Previous page")
            saved(profile, 4)
            app.click("Back to library")
            app.ready("Open CBZ")
            if query(profile / "library.db", "SELECT COUNT(*) FROM LibraryEntries") != [(0,)]:
                raise RuntimeError("Opening a comic changed the library")
            import_library(app, folder, profile / "library.db")
            check_exports(app, folder)

        for name in ["library.db", "reader.db"]:
            if query(profile / name, "PRAGMA integrity_check") != [("ok",)]:
                raise RuntimeError(f"Integrity check failed for {name}")
        print("Passed native picker cancellation, bad archive recovery, spreads, zoom, "
              "focus mode, rename, restart, resume and library integrity.")

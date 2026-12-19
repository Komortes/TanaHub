"""Use the NSIS wizard, Windows UI Automation and the native Open dialog."""

import os
import subprocess
import sys
from pathlib import Path

import win32api
from pywinauto import Desktop
from pywinauto.uia_defines import NoPatternInterfaceError

from reader import after_upgrade, before_upgrade, exercise, in_app_upgrade, launch, wait, workspace


native = Desktop(backend="win32")
accessible = Desktop(backend="uia")


def install(installer, target):
    setup = subprocess.Popen([installer, f"/D={target}"])
    wizard = native.window(process=setup.pid, class_name="#32770", title_re=".*TanaHub.*")
    try:
        wizard.wait("ready", timeout=40)
        forward = wizard.child_window(class_name="Button", control_id=1)

        def advance():
            forward.wait("ready", timeout=40)
            print("Installer:", forward.window_text(), flush=True)
            forward.click()

        # NSIS can label the directory action Next even when it skips the
        # Start Menu page. Wait for the page itself, not just the button text.
        advance()
        directory = wizard.child_window(class_name="Edit", title=str(target))
        directory.wait("visible", timeout=20)
        advance()
        directory.wait_not("visible", timeout=20)
        for _ in range(3):
            forward.wait("ready", timeout=90)
            action = forward.window_text().replace("&", "").strip(" >")
            if action == "Finish":
                # The test starts the app itself with an isolated data directory.
                for button in wizard.descendants(class_name="Button"):
                    if button.is_visible() and "TanaHub" in button.window_text() and button.is_checked():
                        button.uncheck_by_click()
                advance()
                break
            if action not in ("Install", "Next"):
                raise RuntimeError(f"Unexpected installer step: {action}")
            advance()
        if setup.wait(timeout=20) != 0:
            raise RuntimeError("The installer did not exit successfully")
    finally:
        if setup.poll() is None:
            if wizard.exists(timeout=1):
                print("Installer controls:", [c.window_text()[:100] for c in wizard.descendants()
                                              if c.is_visible() and c.window_text()])
            setup.kill()
            setup.wait(timeout=10)


class Windows:
    def __init__(self, process):
        self.window = native.window(title="TanaHub", **({"process": process.pid} if process else {}))
        self.process = process

    def ready(self, name, types=("Button", "SplitButton", "ComboBox")):
        def find():
            if self.process and self.process.poll() is not None:
                raise RuntimeError(f"TanaHub stopped with {self.process.returncode}")
            if self.window.exists(timeout=0.1):
                root = accessible.window(handle=self.window.handle)
                if name == "Import MAL XML":
                    # The WebView2 file button includes its value in the accessible name.
                    return next((node for node in root.descendants(control_type="Button")
                                 if node.window_text().split(":", 1)[0] == name and node.is_enabled()), None)
                for node in root.descendants(title=name):
                    if node.element_info.control_type in types and node.is_enabled():
                        return node

        return wait(f"Waiting for {name}", find)

    def click(self, name):
        print("Activate", name, flush=True)
        node = self.ready(name)
        try:
            node.invoke()
        except NoPatternInterfaceError:
            # WebView2 exposes buttons that open dialogs as popup controls.
            node.click_input()

    def page_x(self, number):
        bounds = self.ready(f"Page {number}", ("Image",)).rectangle()
        if min(bounds.width(), bounds.height()) <= 0:
            raise RuntimeError(f"Missing image on page {number}")
        return bounds.left

    def pick(self, path, mode="comic"):
        title = {"comic": "Open a comic", "import": "Open", "export": "Export your library"}[mode]
        dialog = native.window(process=self.window.process_id(), title=title)
        dialog.wait("ready", timeout=20)
        # WebView2 can keep the owner active while the HTML picker opens.
        # Wait until the actual filename control accepts input.
        field = dialog.child_window(class_name="Edit", found_index=0)
        field.wait("ready", timeout=15)
        field.set_focus()
        if path is None:
            dialog.type_keys("{ESC}")
        else:
            field.set_edit_text(str(path))
            if field.window_text() != str(path):
                raise RuntimeError("The file name field did not accept the path")
            confirm = dialog.child_window(class_name="Button", control_id=1)
            confirm.wait("ready", timeout=10)
            confirm.click_input()
        dialog.wait_not("visible", timeout=20)

    def close(self):
        self.window.close()
        self.window.wait_not("visible", timeout=15)

    def diagnose(self):
        print("Windows:", [(w.class_name(), w.window_text()) for w in
                           native.windows() if "TanaHub" in w.window_text()])
        if self.window.exists(timeout=1):
            root = accessible.window(handle=self.window.handle)
            print("Controls:", [(c.element_info.control_type, c.window_text()[:80])
                                for c in root.descendants() if c.window_text()][:70])


def check_version(client, expected):
    info = win32api.GetFileVersionInfo(str(client), "\\")
    ms, ls = info["FileVersionMS"], info["FileVersionLS"]
    actual = f"{ms >> 16}.{ms & 65535}.{ls >> 16}"
    if actual != expected:
        raise RuntimeError(f"Expected client {expected}, found {actual}")
    print("Installed Windows client version:", actual)


def check_custom_profile(client, standard):
    with workspace() as parent:
        folder = parent / "Моя библиотека & 01"
        folder.mkdir()
        before_upgrade([client], Windows, folder, in_app=True)
        # Only the updater may open this window. Manually restarting here
        # would hide a lost environment override.
        after_upgrade(None, Windows, folder)
        if (standard / "library.db").exists():
            raise RuntimeError("The updater opened the standard library")
        with launch([client], Windows, parent, use_default=True) as app:
            app.click("Settings")
            app.click("Export CSV")
            app.ready("Your library is empty.", ("Text",))
        print("A separate launch still opens the empty standard library.")


if __name__ == "__main__":
    if os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
        raise RuntimeError("Only install on a fresh hosted runner")
    os.environ["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = "--force-renderer-accessibility"
    with workspace(dir=os.environ["RUNNER_TEMP"]) as folder:
        target = folder / "TanaHub"
        package = Path(sys.argv[1]).resolve()
        previous = os.environ.get("UPGRADE_FROM")
        install(package.parent / "previous" / package.name if previous else package, target)
        client = target / "tanahub-client.exe"
        core = target / "TanaHub.Bridge.exe"
        if not (client.is_file() and core.is_file()):
            raise RuntimeError("NSIS did not install the application and its core")
        if previous:
            check_version(client, previous)
            # Only use the hosted runner's fresh standard profile.
            profile = Path(os.environ["APPDATA"]) / "TanaHub"
            profile.mkdir(exist_ok=False)
            if os.environ.get("WINDOWS_PROFILE") == "custom":
                check_custom_profile(client, profile)
            else:
                in_app_upgrade([client], Windows, profile)
        check_version(client, os.environ["TARGET_VERSION"])
        exercise([client], Windows)
        subprocess.run([target / "uninstall.exe", "/S"], check=True, timeout=40)
        wait("Uninstalling TanaHub", lambda: not client.exists() and not core.exists())
        print("Windows uninstaller removed both executables.")

"""Use AT-SPI and a private X display, including the GTK file chooser."""

import os
import subprocess
import sys
from pathlib import Path

import pyatspi as at
from gi.repository import GLib

from reader import after_upgrade, before_upgrade, exercise, in_app_upgrade, wait


def xdo(*args):
    return subprocess.check_output(["xdotool", *args], text=True, timeout=8).strip()


class Linux:
    def __init__(self, process):
        self.process = process
        self.desktop = at.Registry.getDesktop(0)

    def ready(self, name):
        def find():
            if self.process and self.process.poll() is not None:
                raise RuntimeError(f"TanaHub stopped with {self.process.returncode}")
            try:
                return at.findDescendant(self.desktop, lambda node: node.name == name
                                         and node.getState().contains(at.STATE_SENSITIVE))
            except GLib.Error:  # WebKit replaces the accessible tree on navigation.
                return None

        return wait(f"Waiting for {name}", find)

    def click(self, name):
        print("Activate", name, flush=True)
        node = self.ready(name)
        if not node.queryAction().doAction(0):
            raise RuntimeError(f"Cannot activate {name}")

    def page_x(self, number):
        image = self.ready(f"Page {number}")
        x, _, width, height = image.queryComponent().getExtents(at.DESKTOP_COORDS)
        if image.getRole() != at.ROLE_IMAGE or min(width, height) <= 0:
            raise RuntimeError(f"Missing image on page {number}")
        return x

    def pick(self, path, mode="comic"):
        title = {"comic": "Open a comic", "import": "Select File", "export": "Export your library"}[mode]
        chooser = self.ready(title)
        wait("Loading the GTK file chooser", lambda: chooser.getState().contains(at.STATE_ACTIVE))
        if path is None:
            self.click("Cancel")
        else:
            def focused():
                return at.findDescendant(chooser, lambda n: n.getState().contains(at.STATE_FOCUSED))

            def location():
                node = focused()
                return node if node and node.getState().contains(at.STATE_EDITABLE) else None

            # GTK can activate the window before it has focused the file list.
            if mode != "export":
                wait("Loading the folder", focused)
                if not location():
                    xdo("key", "--delay", "90", "ctrl+l")
            field = wait("Waiting for the path field", location)
            field.queryEditableText().setTextContents(str(path))
            wait("Entering file path", lambda: field.queryText().getText(0, -1) == str(path))
            self.click("Save" if mode == "export" else "Open")
        wait("Closing the GTK file chooser", lambda: not at.findDescendant(
            self.desktop, lambda node: node.name == title))

    def close(self):
        window = xdo("search", "--onlyvisible", "--name", "^TanaHub$")
        xdo("windowactivate", "--sync", window, "key", "alt+F4")

    def diagnose(self):
        print("Visible windows:", xdo("search", "--onlyvisible", "--name", ".", "getwindowname", "%@"))
        print("Controls:", [node.name[:100] for node in
                            at.findAllDescendants(self.desktop, lambda n: bool(n.name))][:70])


if __name__ == "__main__":
    os.environ.update(GDK_BACKEND="x11", LIBGL_ALWAYS_SOFTWARE="1", NO_AT_BRIDGE="0")
    manager = subprocess.Popen(["openbox"])
    try:
        if sys.argv[2:3] == ["--before-apt"]:
            before_upgrade([sys.argv[1]], Linux, Path(sys.argv[3]), in_app=False)
        elif sys.argv[2:3] == ["--after-apt"]:
            after_upgrade([sys.argv[1]], Linux, Path(sys.argv[3]))
        elif sys.argv[2:] == ["--upgrade"]:
            in_app_upgrade([sys.argv[1]], Linux)
        else:
            exercise(sys.argv[1:], Linux)
    finally:
        manager.terminate()
        manager.wait(timeout=5)

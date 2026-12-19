"""One-off verification on a clean Windows desktop with no publication."""
import contextlib
import ctypes
import functools
import http.server
import json
import os
from pathlib import Path
import subprocess
import sys
import threading
import time

from reader import after_upgrade, before_upgrade, launch, query, wait, workspace
from windows import Windows, check_version, install

assert os.environ["RUNNER_ENVIRONMENT"] == "github-hosted"
os.environ["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = "--force-renderer-accessibility"
root = Path.cwd()
client_root = root / "src/TanaHub.Client"
temp = Path(os.environ["RUNNER_TEMP"])
candidate = temp / "candidate.exe"
old = root / "artifacts/installer-smoke/win-x64.exe"
profile = Path(os.environ["APPDATA"]) / "TanaHub"
profile_db = profile / "library.db"
mode = sys.argv[1]


def verify_exit():
    def gone():
        output = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq tanahub-client.exe", "/FO", "CSV"])
        return b"tanahub-client.exe" not in output.lower()
    wait("TanaHub did not exit", gone)


def exercise(old, native_ui):
    with workspace(dir=temp) as parent:
        target = parent / "TanaHub"
        install(old, target)
        client = target / "tanahub-client.exe"
        check_version(client, "0.1.5")
        folder = parent / "Тест профиля & библиотека 01"
        folder.mkdir()
        original = query(profile_db, "SELECT * FROM LibraryEntries") if profile_db.exists() else None
        before_upgrade([client], Windows, folder, in_app=native_ui)
        if not native_ui:
            verify_exit()
            # Same ShellExecuteW and flags as tauri-plugin-updater 2.14.
            environment = dict(os.environ, TANAHUB_DATA_DIRECTORY=str(folder / "profile") + os.sep)
            subprocess.run([sys.executable, "-c", """import os,ctypes,sys
result=ctypes.windll.shell32.ShellExecuteW(None, "open", sys.argv[1], "/P /UPDATE /R /ARGS",None, 1)
assert result > 32""", candidate], env=environment, check=True)
        after_upgrade(None, Windows, folder)
        verify_exit()
        check_version(client, "0.1.6")
        assert original == (query(profile_db, "SELECT * FROM LibraryEntries") if profile_db.exists() else None)
        print("PASS: automatic restart used the original Unicode profile, default library untouched")
        with launch([client], Windows, parent, use_default=True) as app:
            app.click("Settings")
            app.ready("Export CSV")
            wait("Need the standard profile", lambda: profile_db.exists())
            assert query(profile_db, "SELECT COUNT(*) FROM LibraryEntries") == [(0,)]
        print("PASS: a new launch uses the separate standard profile")
        verify_exit()
        subprocess.run([target / "uninstall.exe", "/S"], check=True, timeout=40)
        wait("Uninstall failed", lambda: not client.exists())


if mode == "shell":
    assert not profile.exists()
    exercise(old, False)
    sys.exit(0)

assert mode == "updater"
with workspace(dir=temp) as files:
    public = files / "feed"
    public.mkdir()
    cli = client_root / "node_modules/@tauri-apps/cli/tauri.js"
    key = files / "test.key"
    env = dict(os.environ, TAURI_SIGNING_PRIVATE_KEY_PASSWORD="")
    subprocess.run(["node", cli, "signer", "generate", "--ci", "--write-keys", key], stdout=subprocess.DEVNULL, env=env, check=True)
    package = public / "new.exe"
    package.write_bytes(candidate.read_bytes())
    subprocess.run(["node", cli, "signer", "sign", "--private-key-path", key, "--password", "", "--app-version", "0.1.6", package], stdout=subprocess.DEVNULL, env=env, check=True)
    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(http.server.SimpleHTTPRequestHandler, directory=public))
    endpoint = "http://127.0.0.1:" + str(server.server_port)
    (public / "preview.json").write_text(json.dumps({
        "version": "0.1.6", "notes": "Local test",
        "platforms": {"windows-x86_64": {"signature": (public / "new.exe.sig").read_text().strip(), "url": endpoint + "/new.exe"}}
    }), encoding="utf-8")
    config = files / "test.conf.json"
    config.write_text(json.dumps({"plugins":{"updater": {
        "pubkey":(files / "test.key.pub").read_text().strip(), "requireSignedVersion":True,
        "endpoints":[endpoint+"/preview.json"], "dangerousInsecureTransportProtocol":True
    }}}), encoding="utf-8")
    # Use the exact previous native code. Only the test key and loopback URL differ.
    subprocess.run(["git", "restore", "--source=v0.1.5", "--", "src/TanaHub.Client/src-tauri/src", "src/TanaHub.Client/src-tauri/tauri.conf.json"], check=True)
    subprocess.run(["node", cli, "build", "--ci", "--bundles", "nsis", "--config", config, "--", "--locked"], cwd=client_root, check=True)
    previous = next((client_root / "src-tauri/target/release/bundle/nsis").glob("*0.1.5*exe"))
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    try:
        if not profile.exists():
            # Use the release smoke test unmodified, including its default
            # profile check, version checks, reader and uninstall.
            (files / "previous").mkdir()
            (files / "previous" / package.name).write_bytes(previous.read_bytes())
            env = dict(os.environ, UPGRADE_FROM="0.1.5", TARGET_VERSION="0.1.6", WINDOWS_PROFILE="custom")
            subprocess.run([sys.executable, "-B", "-u", Path(__file__).with_name("windows.py"), files / package.name], env=env, check=True)
            print("PASS: verified the signed in-app update, custom and standard profiles, CBZ and uninstall")
        else:
            exercise(previous, True)
    finally:
        server.shutdown()
        thread.join()
        server.server_close()

"""Inspect Windows process arguments on the disposable runner."""
import ctypes
import os
import subprocess
import sys
import time
from pathlib import Path

assert os.environ["RUNNER_ENVIRONMENT"] == "github-hosted"
flag = "--tanahub-update-profile"
target = Path(os.environ["RUNNER_TEMP"]) / "TanaHub" / "tanahub-client.exe"
other = ["--test", "CLI value "]
profile = str(target.parent.parent / "Моя библиотека & 01") + "\\"
tail = [flag, profile + "\\."]


def active():
    return subprocess.check_output(["powershell", "-NoProfile", "-Command",
        "[Console]::OutputEncoding=[Text.UTF8Encoding]::new(); (Get-CimInstance Win32_Process -Filter \"Name='tanahub-client.exe'\").CommandLine"], text=True, encoding="utf-8").strip()


def args(line):
    fn = ctypes.windll.shell32.CommandLineToArgvW
    fn.restype = ctypes.POINTER(ctypes.c_wchar_p)
    count = ctypes.c_int()
    values = fn(line, ctypes.byref(count))
    return list(values[:count.value])


def check(name, directory, source, expected):
    print("Checking", name)
    assert not active()
    if directory is not None:
        os.environ["TANAHUB_DATA_DIRECTORY"] = directory
    else:
        os.environ.pop("TANAHUB_DATA_DIRECTORY", None)
    if expected is None:
        process = subprocess.run([sys.argv[1], "/S", "/UPDATE", "/R", "/ARGS"], timeout=45, check=True)
        time.sleep(2)
        assert not active()
        print("PASS:", name)
        return
    parameters = "/P /UPDATE /R /ARGS " + subprocess.list2cmdline(source)
    rc = ctypes.windll.shell32.ShellExecuteW(None,"open",sys.argv[1],parameters,None,1)
    assert rc > 32
    end = time.time() + 55
    while time.time() < end:
        line = active()
        if line:
            break
        time.sleep(0.5)
    assert line, "no automatic launch"
    print("Observed arguments", repr(args(line)))
    assert Path(args(line)[0]) == target
    assert args(line)[1:] == expected, repr(expected)
    # Only the application we installed in this job is present.
    subprocess.run(["powershell", "-NoProfile", "-Command",
        "$client=Get-Process -Name tanahub-client; if ($client.Path -ne $env:RUNNER_TEMP+'\\TanaHub\\tanahub-client.exe') { throw 'path mismatch' }; $client.CloseMainWindow() | Out-Null; if (-not $client.WaitForExit(6000)) { $client.Kill(); $client.WaitForExit() }"], check=True)
    print("PASS:", name)


check("default profile", None, [], [])
check("spaces and Unicode", profile, [], tail)
check("other arguments", profile, other, other + tail)
check("another update", profile, other + tail, other + tail)
check("forward slashes", "C:/Books/One & Two", [], [flag, "C:/Books/One & Two\\."])
check("invalid quoting", 'C:\\bad"name', [], None)
check("oversized profile", "C:\\" + "x"*12000, [], None)

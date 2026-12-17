"""Single-use local Freefall adapter. No API keys, socket server or model."""
import ctypes as ct
from ctypes import wintypes as wt
import json
import sys
import unicodedata
from freefall import commands, instant
from freefall.act.events import HeldState, Mapping, plan_events
from freefall.act.windows import WindowsBackend
from freefall.safety.gate import SafetyGate

BROWSERS = {"chrome", "brave", "msedge", "firefox", "opera"}
SHORTCUTS = {"press control+tab", "press control+shift+tab", "press control+t",
             "press control+=", "press control+-", "press control+f",
             "press alt+left", "press alt+right", "press control+r"}
ALIASES = {"नीचे स्क्रॉल करो":"scroll down", "ऊपर स्क्रॉल करो":"scroll up",
           "scroll karo":"scroll down", "neeche scroll karo":"scroll down",
           "upar scroll karo":"scroll up", "अगला टैब":"next tab", "नया टैब":"new tab",
           "zoom in karo":"zoom in", "zoom out karo":"zoom out", "पीछे जाओ":"go back"}

def require(condition):
    if not condition:
        raise ValueError("blocked")

def plan(text, app, width, height, left=0, top=0):
    require(0 < len(text) <= 500 and 100 <= width <= 32000 and 100 <= height <= 32000)
    require(all(unicodedata.category(c)[0] != "C" and c not in "\u2028\u2029" for c in text))
    text = ALIASES.get(text.lower(), text)
    intent = instant.match(text, platform="windows", app=app)
    require(intent and intent.kind in {"scroll", "press", "type"})
    lines = instant.plan(intent, width, height)
    require(len(lines) == 1)
    cmd = commands.parse_line(lines[0], width=width, height=height)
    require(isinstance(cmd, commands.Command))
    if cmd.verb == "press":
        require(app in BROWSERS and cmd.raw in SHORTCUTS)
    elif cmd.verb == "type":
        value = cmd.args["text"]
        require(app == "notepad" and 0 < len(value) <= 300 and value.isprintable())
    else:
        require(cmd.verb == "scroll" and app in BROWSERS | {"notepad", "explorer"})
        require(abs(cmd.args["dy"]) <= 3600 and cmd.args["dx"] == 0)
    gate = SafetyGate(platform="windows")
    for decision in (gate.rule_check(cmd), gate.line_check(cmd)):
        require(not decision or decision.action != "deny")
    events = plan_events(cmd, Mapping(width, height, left, top, width, height), HeldState())
    require(events)
    return cmd.raw, events

class ThreadInfo(ct.Structure):
    _fields_ = [("size", wt.DWORD), ("flags", wt.DWORD)] + [
        (name, wt.HWND) for name in ("active", "focus", "capture", "menu", "move", "caret")
    ] + [("rect", wt.RECT)]

def editor(u, hwnd):
    state = ThreadInfo()
    state.size = ct.sizeof(state)
    thread = u.GetWindowThreadProcessId(wt.HWND(hwnd), None)
    require(thread and u.GetGUIThreadInfo(thread, ct.byref(state)))
    require(state.focus and u.GetAncestor(state.focus, 2) == hwnd)
    name = ct.create_unicode_buffer(100)
    require(u.GetClassNameW(wt.HWND(state.focus), name, len(name)))
    require(name.value.lower() in {"edit", "richeditd2dpt", "richedit50w"})
    require(not u.GetWindowLongW(wt.HWND(state.focus), -16) & 0x20)
    return state.focus

def drive(req):
    # An action is re-planned from its original phrase, never from generated code.
    hwnd = req["window"]
    u = ct.WinDLL("user32", use_last_error=True)
    u.GetForegroundWindow.restype = wt.HWND
    u.WindowFromPoint.argtypes = [wt.POINT]
    u.WindowFromPoint.restype = wt.HWND
    u.GetAncestor.argtypes = [wt.HWND, wt.UINT]
    u.GetAncestor.restype = wt.HWND
    backend = WindowsBackend()
    def guard():
        pid = wt.DWORD()
        require(hwnd and u.GetForegroundWindow() == hwnd)
        u.GetWindowThreadProcessId(wt.HWND(hwnd), ct.byref(pid))
        require(pid.value == req["pid"] and not (u.GetAsyncKeyState(27) & 0x8000))
    guard()
    for key in (1, 2, 16, 17, 18, 91, 92):
        require(not u.GetAsyncKeyState(key) & 0x8000)
    box = wt.RECT()
    require(u.GetClientRect(wt.HWND(hwnd), ct.byref(box)))
    origin = wt.POINT()
    require(u.ClientToScreen(wt.HWND(hwnd), ct.byref(origin)))
    line, events = plan(req["text"], req["app"], box.right, box.bottom, origin.x, origin.y)
    require(line == req["approved"])
    field = editor(u, hwnd) if line.startswith("type ") else None
    if line.startswith("scroll "):
        pt = wt.POINT(origin.x + box.right // 2, origin.y + box.bottom // 2)
        require(u.GetAncestor(u.WindowFromPoint(pt), 2) == hwnd)
    # Submit one key chord as a single batch so modifiers cannot be left held by cancellation.
    inputs = []
    send = backend._dispatch
    backend._dispatch = inputs.extend
    for event in events:
        backend.post(event)
    guard()
    require(bool(inputs))
    if field:
        require(editor(u, hwnd) == field)
    send(inputs)
    return "dispatched" if u.GetForegroundWindow() == hwnd else "focus changed"

def check():
    cases = [("next tab","chrome"),("type hello","notepad"),("scroll down","explorer"),
             ("नया टैब","brave"),("zoom in","msedge"),("go back","firefox")]
    for text, app in cases:
        plan(text, app, 800, 600)
    for phrase, app in [("press win+r","chrome"),("press enter","chrome"),("press ctrl+w","chrome"),
                        ("type secret","chrome"),("type hello\nworld","notepad"),("scroll down","cmd"),
                        ("open powershell","msedge"),("click","chrome"),("next tab","notepad")]:
        try:
            plan(phrase, app, 800, 600)
        except ValueError:
            continue
        raise RuntimeError("unsafe plan")
    print("PASS Freefall plans and 9 blocked requests, no input sent")

if __name__ == "__main__":
    if sys.argv[1:] == ["--check"]:
        check()
    else:
        try:
            req = json.loads(sys.stdin.buffer.readline(16384))
            if req["mode"] == "plan":
                result = plan(req["text"], req["app"], req["width"], req["height"])[0]
            else:
                require(req["mode"] == "drive")
                result = drive(req)
            print(json.dumps(result))
        except Exception:
            print("null")

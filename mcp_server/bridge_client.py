"""Persistent NDJSON client for the C# SolidWorks Interop bridge (sw_bridge.exe)."""

from __future__ import annotations

import atexit
import itertools
import json
import subprocess
import threading
from pathlib import Path
from typing import Any


PROJECT_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_BRIDGE_EXE = PROJECT_ROOT / "bridge" / "bin" / "sw_bridge.exe"


class BridgeError(RuntimeError):
    """Raised when the C# SolidWorks bridge returns an error or fails to communicate."""


class SwBridgeClient:
    """Thread-safe persistent subprocess client for sw_bridge.exe (STA NDJSON)."""

    def __init__(self, bridge_exe: Path | str = DEFAULT_BRIDGE_EXE) -> None:
        self._bridge_exe = Path(bridge_exe)
        self._proc: subprocess.Popen[str] | None = None
        self._lock = threading.Lock()
        self._id_counter = itertools.count(1)
        atexit.register(self.close)

    def _ensure_started(self) -> subprocess.Popen[str]:
        if self._proc is not None and self._proc.poll() is None:
            return self._proc

        if not self._bridge_exe.is_file():
            raise BridgeError(
                f"C# SolidWorks bridge not found at '{self._bridge_exe}'. "
                "Run bridge\\build_bridge.ps1 first."
            )

        self._proc = subprocess.Popen(
            [str(self._bridge_exe)],
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            encoding="utf-8",
            bufsize=1,
            cwd=str(self._bridge_exe.parent),
        )
        return self._proc

    def call(self, cmd: str, params: dict[str, Any] | None = None) -> Any:
        """Send one NDJSON command to the STA C# bridge and return its `data` payload."""
        with self._lock:
            proc = self._ensure_started()
            assert proc.stdin is not None and proc.stdout is not None

            req_id = next(self._id_counter)
            payload = {"id": req_id, "cmd": cmd, "params": params or {}}
            line = json.dumps(payload, ensure_ascii=True)

            try:
                proc.stdin.write(line + "\n")
                proc.stdin.flush()
                raw_resp = proc.stdout.readline()
            except Exception as exc:  # noqa: BLE001
                self._restart_locked()
                raise BridgeError(f"Communication with sw_bridge.exe failed: {exc}") from exc

            if not raw_resp:
                err_out = ""
                if proc.stderr is not None:
                    try:
                        err_out = proc.stderr.read().strip()
                    except Exception:  # noqa: BLE001
                        pass
                self._restart_locked()
                raise BridgeError(
                    f"sw_bridge.exe closed unexpectedly while executing '{cmd}'."
                    + (f" stderr: {err_out}" if err_out else "")
                )

            try:
                resp = json.loads(raw_resp)
            except json.JSONDecodeError as exc:
                raise BridgeError(f"Invalid JSON from sw_bridge.exe: {raw_resp[:300]}") from exc

            if not resp.get("ok"):
                err_type = resp.get("error_type", "BridgeError")
                err_msg = resp.get("error", "Unknown error")
                raise BridgeError(f"[{err_type}] {err_msg}")

            return resp.get("data")

    def _restart_locked(self) -> None:
        if self._proc is not None:
            try:
                self._proc.terminate()
                self._proc.wait(timeout=3.0)
            except Exception:  # noqa: BLE001
                try:
                    self._proc.kill()
                except Exception:  # noqa: BLE001
                    pass
            self._proc = None

    def close(self) -> None:
        with self._lock:
            if self._proc is not None:
                try:
                    if self._proc.stdin is not None:
                        self._proc.stdin.close()
                    self._proc.wait(timeout=3.0)
                except Exception:  # noqa: BLE001
                    self._restart_locked()
                self._proc = None


_SINGLETON: SwBridgeClient | None = None
_SINGLETON_LOCK = threading.Lock()


def get_bridge_client() -> SwBridgeClient:
    global _SINGLETON
    with _SINGLETON_LOCK:
        if _SINGLETON is None:
            _SINGLETON = SwBridgeClient()
        return _SINGLETON

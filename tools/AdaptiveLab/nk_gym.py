"""Wrap a local AdaptiveLab Release build as a 60 Hz Gymnasium environment.

    python tools/AdaptiveLab/nk_gym.py

This runs Gymnasium's checker for each seat. Use one BattleEnv per worker.
"""
from __future__ import annotations

import json
from pathlib import Path
import subprocess

import gymnasium as gym
import numpy as np
from gymnasium import spaces


class BattleEnv(gym.Env):
    """Each discrete action selects one legal direction/button chord for one tick.

    Coordinates are reflected for seat 1. The first four ticks always use neutral
    input and blank observations. Starting at frame 4 each observation is from
    four ticks ago, just like live policy inference. Round timeout is a genuine
    BattleCore terminal result. Apply Gymnasium TimeLimit for shorter rollouts.
    """

    metadata = {"render_modes": []}

    def __init__(self, seat: int = 0, fighter: str | None = None):
        if seat not in (0, 1):
            raise ValueError("seat must be 0 or 1")
        here = Path(__file__).resolve().parent
        binary = here / "bin" / "Release" / "net8.0" / "AdaptiveLab.dll"
        if not binary.is_file():
            raise FileNotFoundError("Build tools/AdaptiveLab in Release first")
        command = ["dotnet", str(binary), "gym", "--seat", str(seat)]
        if fighter is not None:
            command.extend(["--fighter", fighter])
        self._process = subprocess.Popen(
            command, cwd=here.parents[1], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
            text=True, encoding="utf-8", bufsize=1,
        )
        try:
            hello = self._reply()
            self.delay = hello["delay"]
            self.action_bits = tuple(hello["actions"])
            self.action_space = spaces.Discrete(len(self.action_bits))
            self.observation_space = spaces.Box(-1, 1, shape=(hello["size"],), dtype=np.float32)
        except Exception:
            self.close()
            raise

    def _reply(self, **request):
        if request:
            self._process.stdin.write(json.dumps(request) + "\n")
            self._process.stdin.flush()
        line = self._process.stdout.readline()
        if not line:
            raise RuntimeError("AdaptiveLab exited before replying")
        result = json.loads(line)
        if "error" in result:
            raise RuntimeError(result["error"])
        return result

    def reset(self, *, seed=None, options=None):
        super().reset(seed=seed)
        if seed is None:
            seed = self.np_random.integers(2**32)
        state = self._reply(op="reset", seed=int(seed) % (2**32))
        return np.asarray(state["observation"], dtype=np.float32), state["info"]

    def step(self, action):
        if not self.action_space.contains(action):
            raise ValueError("action must be an index into action_bits")
        state = self._reply(op="step", action=int(action))
        return (np.asarray(state["observation"], dtype=np.float32),
                state["reward"], state["terminated"], False, state["info"])

    def close(self):
        process = self._process
        if process.poll() is None:
            try:
                process.stdin.close()
                process.wait(timeout=5)
            except (BrokenPipeError, subprocess.TimeoutExpired):
                process.kill()
                process.wait()
        process.stdout.close()


if __name__ == "__main__":
    from gymnasium.utils.env_checker import check_env

    for side in (0, 1):
        with BattleEnv(seat=side) as env:
            check_env(env, skip_render_check=True)
            obs, info = env.reset(seed=42)
            assert not info["ready"] and not obs.any()
            for i in range(env.delay):
                obs, _, _, _, info = env.step(env.action_bits.index(16))
                assert info["ready"] == (i + 1 == env.delay)
            assert np.any(obs) and not np.any(obs[-8:])
            print(f"seat {side} passed with {env.observation_space} and {env.action_space}")

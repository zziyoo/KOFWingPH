"""Keep raw F6 artifacts in the dedicated work directory."""
import os
from pathlib import Path

WORK = Path("D:/KOF-F6")


def check_location(folder, relative):
    tree = Path.cwd().resolve()
    if (not WORK.is_absolute() or WORK.resolve() != WORK or
            tree not in (WORK / "base", WORK / "live") or Path(__file__).resolve().parents[3] != WORK / "live"):
        raise ValueError("use an F6 checkout and the candidate gates")
    for name in ("TMP", "TEMP", "PYTHONUSERBASE", "DOTNET_CLI_HOME", "NUGET_PACKAGES"):
        if not Path(os.environ[name]).resolve().is_relative_to(WORK):
            raise ValueError("load environment.ps1 before running local gates")
    if Path(folder).resolve() != WORK / relative:
        raise ValueError("unexpected private gate directory")
    return Path(folder).resolve()

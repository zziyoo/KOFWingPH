"""Watch only the launched gate and stop its process tree before the D: reserve."""
import shutil
import subprocess
import sys
import time


def free():
    return shutil.disk_usage("D:/").free


limit = 3 * 1024**3 + 24 * 1024**2
lowest = free()
if lowest < limit:
    sys.exit("Insufficient scratch above 3 GiB")
child = subprocess.Popen(sys.argv[1:])
while child.poll() is None:
    lowest = min(lowest, free())
    if lowest < limit:
        subprocess.run(["taskkill", "/PID", str(child.pid), "/T", "/F"], check=False)
        child.wait(timeout=10)
        sys.exit("Stopped at the D: reserve")
    time.sleep(0.25)
print("minimum free", lowest)
sys.exit(child.returncode)

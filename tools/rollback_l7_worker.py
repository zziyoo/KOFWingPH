"""Run one bounded local CPU worker beside the pair. Never use as an idle sample."""
from pathlib import Path
import argparse
import csv
import os
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('directory', type=Path)
    args = parser.parse_args()
    output = args.directory.resolve(strict=True)
    if output.drive.lower() != 'd:':
        parser.error('Use a new evidence folder on D:')
    begin = time.perf_counter()
    # One logical core, 10 ms of work per 20 ms. Measure the actual duty cycle.
    with (output / 'worker.csv').open('x', newline='', encoding='utf-8') as f:
        writer = csv.writer(f)
        writer.writerow(('pid', 'qpcSeconds', 'elapsedSeconds', 'cpuSeconds'))
        cursor = begin
        while cursor - begin < 130 and not (output / 'stop').exists():
            writer.writerow((os.getpid(), cursor, cursor - begin, time.process_time()))
            f.flush()
            for _ in range(50):
                tick = time.perf_counter()
                while time.perf_counter() < tick + .010:
                    pass
                time.sleep(max(0, tick + .020 - time.perf_counter()))
            cursor = time.perf_counter()


if __name__ == '__main__':
    main()

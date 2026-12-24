#!/usr/bin/env python3
# asoyon by y0f (jonathan)
import sys

if sys.version_info < (3, 11):
    sys.exit("harness.py needs Python 3.11 or newer")

from asoharness.cli import main

if __name__ == "__main__":
    sys.exit(main())

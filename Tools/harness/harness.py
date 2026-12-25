#!/usr/bin/env python3
# asoyon by y0f (jonathan), https://github.com/y0f/asoyon
# Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
import sys

if sys.version_info < (3, 11):
    sys.exit("harness.py needs Python 3.11 or newer")

from asoharness.cli import main

if __name__ == "__main__":
    sys.exit(main())

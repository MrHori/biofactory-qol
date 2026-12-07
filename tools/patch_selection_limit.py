# Biofactory: bigger Copy / Cut selection, patched locally (no DLL download)
#
# What it does: in Biofactory.Tools.dll the copy tool clamps the drag box to
#   int num = 31;   -> max 63 x 63 cells
# The compiled instruction is  "ldc.i4.s 31"  = bytes 1F 1F at file offset 0x6A18.
# This script changes only the second byte (the operand) to 0x7F (127), which gives
#   int num = 127;  -> max 255 x 255 cells (16x the vanilla area).
#
# Nothing else in the file is touched. The script verifies the file is the expected
# vanilla build before patching and keeps a .bak copy next to it.

import hashlib
import os
import shutil
import sys

DLL = r"C:\Program Files (x86)\Steam\steamapps\common\Biofactory Playtest\Biofactory_Data\Managed\Biofactory.Tools.dll"

VANILLA_SHA256 = "B247A27740A53420A381E7D47BB43EB36BDE4B11694191BBDE3E5FFEFD950A93"
OFFSET = 0x6A18           # start of the "ldc.i4.s 31" instruction
EXPECTED = bytes([0x1F, 0x1F])
NEW_OPERAND = 0x7F        # 127


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def main():
    if not os.path.exists(DLL):
        print("Game file not found:\n  ", DLL)
        return 1

    digest = sha256(DLL)
    print("File:      ", DLL)
    print("SHA-256:   ", digest)

    with open(DLL, "rb") as f:
        data = bytearray(f.read())

    if data[OFFSET:OFFSET + 2] == bytes([0x1F, NEW_OPERAND]):
        print("Already patched (operand is already 127) - nothing to do.")
        return 0

    if digest != VANILLA_SHA256:
        print("\nThis is not the expected vanilla 0.0.53 file.")
        print("Expected SHA-256:", VANILLA_SHA256)
        print("Patch aborted, the file was NOT modified.")
        return 2

    if data[OFFSET:OFFSET + 2] != EXPECTED:
        print("Unexpected bytes at the patch offset - aborting.")
        return 3

    backup = DLL + ".bak"
    if not os.path.exists(backup):
        shutil.copy2(DLL, backup)
        print("Backup:    ", backup)

    data[OFFSET + 1] = NEW_OPERAND
    with open(DLL, "wb") as f:
        f.write(data)

    print("Patched:   limit 31 -> 127 (max selection 63x63 -> 255x255)")
    print("New SHA-256:", sha256(DLL))
    return 0


if __name__ == "__main__":
    sys.exit(main())

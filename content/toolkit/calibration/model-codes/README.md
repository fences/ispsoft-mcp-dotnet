# Model-code fixtures (`0x10`)

These 23 tiny `.MPU` exports were produced by the user in ISPSoft 3.20, one per
available DVP series. Every package contains the same two-network demo program;
only the 152-byte header differs, at offset `0x10`.

The canonical mapping is `catalog/plc-models.json`. The fixtures exist only to
lock the header-code identity in the extension test suite. They are **not**
instruction calibration: they do not prove that a series supports a specific
instruction or firmware level.

| File | Header `0x10` | Series |
|---|---:|---|
| `EX.MPU` | 3 | DVP-EX |
| `ES_EC.MPU` | 4 | DVP-ES/EC (combined label; ambiguous) |
| `SS.MPU` | 6 | DVP-SS |
| `ES2.MPU` | 8 | DVP-ES2 |
| `EX2.MPU` | 9 | DVP-EX2 |
| `SA.MPU` | 12 | DVP-SA |
| `EC38K.MPU` | 13 | DVP-EC3-8K |
| `SX.MPU` | 14 | DVP-SX |
| `SS2.MPU` | 15 | DVP-SS2 |
| `SX2.MPU` | 16 | DVP-SX2 |
| `SA2.MPU` | 17 | DVP-SA2 |
| `MC.MPU` | 18 | DVP-MC |
| `SE.MPU` | 19 | DVP-SE |
| `EH.MPU` | 20 | DVP-EH |
| `EH2.MPU` | 21 | DVP-EH2 |
| `SC.MPU` | 22 | DVP-SC |
| `SV.MPU` | 23 | DVP-SV |
| `EH2L.MPU` | 24 | DVP-EH2-L |
| `EH3.MPU` | 25 | DVP-EH3 |
| `SV2.MPU` | 26 | DVP-SV2 |
| `EH3L.MPU` | 27 | DVP-EH3-L |
| `ES2E.MPU` | 29 | DVP-ES2-E |
| `SE2.MPU` | 50 | DVP-SE2 |

`DVP-ES3`, `DVP-ES3-TEC`, `DVP-EX3`, `DVP-SX3` and `DVP-SV3` are not present
because they were not selectable in the 3.20 exports. Firmware and the exact
CPU model are not stored in the package header or `Unzipped.src`.

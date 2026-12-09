# calibration/

نمونهٔ مرجع و تست رگرسیون انکودر.

## چرا وجود دارد

برای اینکه مطمئن شویم تولیدکنندهٔ متن، دقیقاً همان چیزی را می‌نویسد که ISPSoft 3.22 می‌نویسد، یک FB کوچک با ۲۱ شبکه در خود ISPSoft ساخته و اکسپورت شد. سپس تعریف همان شبکه‌ها به زبان این مخزن نوشته شد و متن تولیدی با متن دیکودشده مقایسه شد: **بایت‌به‌بایت یکسان**.

| فایل | نقش |
|---|---|
| `SampleFbGuide.FBU` | خروجی واقعی ISPSoft (منبع حقیقت) |
| `SampleFbGuide.src.txt` | متن دیکودشدهٔ همان بسته |
| `SampleFbGuide.ps1` | تعریف همان شبکه‌ها با `Ld*` (ورودی تست) |
| `CAL_TMRCNT.FBU` | اکسپورت واقعی ۱۷ شبکه: TMR، CNT، کنتاکت/ریست تایمر و کانتر، و ۷ دستور عمومی |
| `CAL_TMRCNT.src.txt` | متن دیکودشدهٔ همان بسته (مرجع تست دستورها) |
| `CAL_DCMP_DZCP.FBU` / `.src.txt` / `.ps1` | ۲ شبکه: `DCMP`/`DZCP` با `ARRAY[3] OF BOOL` |
| `CAL_DXCH_DBCD.FBU` / `.src.txt` / `.ps1` | ۳ شبکه: `DXCH`/`DBCD`/`DBIN` (encoding-only) |
| `CAL_MUL_DIV.FBU` / `.src.txt` / `.ps1` | ۳ شبکه: `DIV16`/`MUL16`/`MUL32` |
| `CAL_RANGE.FBU` / `.src.txt` / `.ps1` | ۵ شبکه: `SMOV`/`FMOV`/`DFMOV`/`ZRST` (DFMOV/ZRST encoding-only) |
| `CAL_TABLE.FBU` / `.src.txt` / `.ps1` | ۱۲ شبکه: shift/FIFO/`DECO`/`ENCO`/`SUM`/`MEAN` (بخشی encoding-only) |
| `CAL_DXCH_DBCD_V2.FBU` / `.src.txt` / `.ps1` | ۳ شبکه: `DXCH`/`DBCD`/`DBIN` با `VAR_IN_OUT`؛ اکنون verified |
| `CAL_RANGE_V2.FBU` / `.src.txt` / `.ps1` | ۵ شبکه: `SMOV`/`FMOV`/`DFMOV`/`ZRST` با آرایه/بازه؛ verified |
| `CAL_TABLE_V2.FBU` / `.src.txt` / `.ps1` | ۱۲ شبکه: منبع اسکالر shift/FIFO، `DECO` ۱۶بیتی، `SUM`/`MEAN`؛ **NET8 اشتباهاً `DECO` است، نه `ENCO`** |
| `CAL_MUL_DIV_API22.FBU` / `.src.txt` / `.ps1` | ۳ شبکه: `MUL` با مقصد `DWORD` و `DIV` با `ARRAY[2] OF WORD` و `DWORD` |
| `CAL_BMOV_ARRAY.FBU` / `.src.txt` / `.ps1` | ۲ شبکه: `BMOV` با `DEST[0]`/`DEST[1]` و `n` ثابت/متغیر |
| `CAL_ARRAY_CONTACT.FBU` / `.src.txt` / `.ps1` | ۵ شبکه: `ZCP` با آرایه و کنتاکت/کویل ایندکس‌شده |
| `CAL_ARRAY_BOUNDS.FBU` / `.src.txt` / `.ps1` | ۳ شبکه: نرمال‌سازی `ARRAY [8]` و `BOUND_ARR[0]`/`[7]` |
| `CAL_VAR_IN_OUT_SCALAR.FBU` / `.src.txt` / `.ps1` | ۲ شبکه: `VAR_IN_OUT` اسکالر با initial خالی، `INC`/`MOV` |

اجرا:

```powershell
pwsh -NoProfile -File tools/Test-IspsoftPou.ps1
```

## هر شبکه چه چیزی را پوشش می‌دهد

| شبکه | موضوع |
|---|---|
| CAL-01 | سری سه کنتاکت |
| CAL-02, CAL-03 | شاخهٔ ۲ و ۳ تایی، عرض یکسان |
| CAL-04 | شاخه میان دو بخش سری |
| CAL-05 | شاخه با عرض نامساوی (یک `TYPE=5`) |
| CAL-06 | کنتاکت بسته داخل شاخه |
| CAL-07 | شاخهٔ تودرتو |
| CAL-08 … CAL-13 | هر شش مقایسه، با متغیر و با ثابت |
| CAL-14 … CAL-16 | `MOV`، `ADD` با عملوند متغیر و ثابت |
| CAL-17 … CAL-19 | کویل `OUT`، `SET`، `RST` و `SET` روی شاخه |
| CAL-20 | شاخه با یک پایهٔ زنجیرهٔ مقایسه |
| CAL-21 | کنتاکت سری + مقایسه در یک رانگ |

## نکات ساخت این FB (برای کالیبراسیون‌های بعدی)

- نام‌های `E` و `F` رزرو هستند؛ از `G` و `H` استفاده شد.
- همهٔ متغیرها محلی (`VAR`) تعریف شدند.
- عنوان شبکه‌ها `CAL-01` … `CAL-21` (کامنت فارسی پذیرفته نشد).
- اگر شبکه‌ای در ISPSoft ساخته نشد، همان را حذف/جایگزین کن و در گزارش بنویس؛ بقیهٔ شبکه‌ها مستقل هستند.

## CAL_TMRCNT — دستورها و تایمر/کانتر

| شبکه | موضوع |
|---|---|
| CAL-01, CAL-02 | `TMR` با مقدار ثابت و متغیر |
| CAL-03, CAL-04 | کنتاکت باز/بستهٔ تایمر |
| CAL-05, CAL-06 | `CNT` با مقدار ثابت و متغیر |
| CAL-07, CAL-08 | کنتاکت کانتر و ترکیب سری تایمر+کانتر |
| CAL-09, CAL-10 | ریست کانتر و تایمر با کویل `(R)` |
| CAL-11 … CAL-17 | `SUB`, `MUL`, `DIV`, `INC`, `DEC`, `BMOV`, `XCH` |

نکته‌ها: تایمر/کانتر در این نمونه با آدرس دستگاه (`T1`, `C1`) استفاده شده‌اند، پس اعلان متغیر محلی `TIMER`/`COUNTER` هنوز کالیبره نشده است. در `BMOV` بایت‌های نمونه `W1,W2 > K2` است؛ با ترتیب کالیبره‌شدهٔ `S,n > D` این یعنی `S=W1`, `n=W2`, `D=K2` (نه `S,D > N`). مقصد `DIV` دستگاه `D1` بود.

## بسته‌های 2026-10-29 (CALIBRATION-REPORT-3)

`CAL_DXCH_DBCD_V2`، `CAL_RANGE_V2`، `CAL_TABLE_V2`، `CAL_MUL_DIV_API22`،
`CAL_BMOV_ARRAY`، `CAL_ARRAY_CONTACT`، `CAL_ARRAY_BOUNDS` و
`CAL_VAR_IN_OUT_SCALAR` با همان روش دیکود و بایت‌به‌بایت بازتولید شدند.

- `CAL_TABLE_V2#NET8` واقعاً `DECO/132` است، نه `ENCO/134`؛ پس این بسته برای
  `ENCO` ناقص است و باید اصلاح شود.
- `CAL_ARRAY_BOUNDS#NET2` اشتباهاً همان `BOUND_ARR[0]` را تکرار می‌کند؛
  `BOUND_ARR[7]` فقط در `NET3` دیده می‌شود.
- `CAL_RANGE_V2#NET1` مقدار `m1=1` دارد (spec مقدار `2` را پیشنهاد داده بود).
- `BMOV` در `.src` گروه ۱ = `S,n` و گروه ۲ = `D` دارد؛ این با
  `CAL_BMOV_ARRAY#NET1/2` اثبات شد.

## افزودن کالیبراسیون جدید

برای هر عنصر ناشناخته یک جفت فایل اضافه کن:

```text
calibration/
├─ CAL_<TOPIC>.FBU        اکسپورت واقعی از ISPSoft
└─ CAL_<TOPIC>.src.txt    خروجی Decode-IspsoftPackage.ps1
```

و در صورت نیاز تعریف متناظر `CAL_<TOPIC>.ps1` برای تست رگرسیون. جزئیات در `docs/06-unknown-element-protocol.md`.

## اجرای تست پنج بستهٔ 2026-10-28

```powershell
foreach ($n in 'CAL_DCMP_DZCP','CAL_DXCH_DBCD','CAL_MUL_DIV','CAL_RANGE','CAL_TABLE') {
    pwsh -NoProfile -File tools/Test-IspsoftPou.ps1 `
        -Definition "calibration\$n.ps1" `
        -Expected "calibration\$n.src.txt"
}
```

همهٔ پنج مورد باید `PASS: generated source matches ISPSoft export` بدهند. بسته‌های
`CAL_DXCH_DBCD`، `CAL_RANGE` و بخشی از `CAL_TABLE` عمداً `encoding-only` هستند؛
پاس‌شدن این تست فقط encoding را قفل می‌کند، نه FB-safe بودن را.

## اجرای تست هشت بستهٔ 2026-10-29

```powershell
foreach ($n in 'CAL_DXCH_DBCD_V2','CAL_RANGE_V2','CAL_TABLE_V2','CAL_MUL_DIV_API22','CAL_BMOV_ARRAY','CAL_ARRAY_CONTACT','CAL_ARRAY_BOUNDS','CAL_VAR_IN_OUT_SCALAR') {
    pwsh -NoProfile -File tools/Test-IspsoftPou.ps1 `
        -Definition "calibration\$n.ps1" `
        -Expected "calibration\$n.src.txt"
}
```

هر هشت مورد باید بایت‌به‌بایت پاس شوند. این تست فقط round-trip انکودر را ثابت
می‌کند؛ پذیرش FB-safe و policyها در گیت افزونه بررسی می‌شود.

## بسته‌های Program (`.MPU`)

| فایل | پوشش |
|---|---|
| `CAL_PRG_IO.MPU` / `.src.txt` / `.ps1` | ۱۴ شبکه: I/O مستقیم `X/Y`، `TMR`، `CNT`، `MOV` |
| `CAL_PRG_FB_CALL.MPU` / `.src.txt` / `.ps1` | ۱ شبکه: FB call با پین‌ها و کویل ENO |
| `CAL_PRG_MULTI.MPU` / `.src.txt` / `.ps1` | ۱۳ شبکه: ۷ instance، فراخوانی بدون پین، `TYPE=29`، `EI`، ROOT خالی |
| `CAL_KN_OPERANDS.MPU` / `.src.txt` / `.ps1` | ۹ شبکه: `KnX/KnY/KnM` در `BIN`/`BCD`/`MOV`/`CML`/`BMOV`/`DBIN`/`DBCD` |

اجرا:

```powershell
foreach ($n in 'CAL_PRG_IO','CAL_PRG_FB_CALL','CAL_PRG_MULTI') {
    pwsh -NoProfile -File tools/Test-IspsoftPou.ps1 `
        -Definition "calibration\$n.ps1" `
        -Expected "calibration\$n.src.txt" `
        -Kind PRG
}
```

ساخت:

```powershell
pwsh -NoProfile -File tools/New-IspsoftProgram.ps1 `
  -Definition calibration/CAL_PRG_IO.ps1 `
  -Template calibration/CAL_PRG_IO.MPU -Verify
```

`SampleProgram.MPU` قالب هدر مدل ۸ است؛ برای مدل ۹ و ۱۵ از خود همان نمونه‌های
`CAL_PRG_*.MPU` استفاده کن. جزئیات: `docs/08-program-format.md`.

`CAL_KN_OPERANDS` یک export واقعی با `P_En_Eno=FALSE`، `P_Version` خالی و دو
کامنت دارای فاصلهٔ انتهایی است؛ `Test-Calibration.ps1` برای همین نمونه از
`-NormalizeMetadata -TrimTrailingWhitespace` استفاده می‌کند. بدنهٔ شبکه‌ها
بایت‌به‌بایت مقایسه می‌شود.

## CAL_BRANCH_SHAPES — اثبات `LNK_L = maxWidth`

`CAL_BRANCH_SHAPES.FBU` یک اکسپورت واقعی ISPSoft (FB، مدل ۸) با هفت شکل شاخه
است. این فایل فقط برای decode/layout است: NET3 از `M0..M2` داخل FB استفاده
می‌کند، پس gate افزونه آن را به‌عنوان build رد می‌کند؛ این FB را build نکن.

| NET | شکل | `LNK_C` | `LNK_L` |
|---|---|---:|---:|
| S1 | `(A∧B) ∨ (C∧D)` | 2 | 2 |
| S2 | `A∧B∧(C∨D)` | 2 | 1 |
| S3 | `(A∧B) ∨ C` | 2 | 2 |
| S4 | سه leg دوستونی | 3 | 2 |
| S5 | prefix + 2\|2 | 2 | 2 |
| S6 | 2\|2 + suffix | 2 | 2 |
| S7 | prefix + 2\|2 + suffix | 2 | 2 |

این جدول نشان می‌دهد `LNK_L` عرض بزرگ‌ترین leg است، نه `1 + padding`. تعریف
قابل‌build متناظر با M/Y در `CAL_BRANCH_SHAPES_PRG.ps1` است:

```powershell
pwsh -NoProfile -File tools/Test-IspsoftPou.ps1 `
  -Definition calibration/CAL_BRANCH_SHAPES_PRG.ps1 `
  -Expected calibration/CAL_BRANCH_SHAPES_PRG.src.txt -Kind PRG
```

تست موقعیت‌یابی/چیدمان این نمونه در افزونه:
`test/ladder.calibration.test.ts` (decode `.FBU` و بررسی هر هفت شبکه).

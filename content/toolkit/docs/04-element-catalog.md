# ۰۴ — کاتالوگ عناصر (انسانی)

نسخهٔ ماشین‌خوان: `catalog/ispsoft-3.22.json` — **منبع حقیقت** برای ابزارها و مدل‌های هوش مصنوعی.

وضعیت‌ها:

| وضعیت | معنا | اجازهٔ استفاده در تولید |
|---|---|---|
| `verified` | با کالیبراسیون بایت‌به‌بایت تأیید شده | بله |
| `encoding-only` | encoding از بستهٔ واقعی ثبت شده، ولی شکل/scope هنوز برای FB امن نیست | **نه** — اول نمونهٔ اصلاحی |
| `observed-only` | در اکسپورت واقعی دیده شده، ساختارش کامل decode نشده | **نه** — اول کالیبره یا از کاربر بپرس |
| `unknown` | هیچ داده‌ای نیست | **نه** — حتماً از کاربر بپرس |

## کنتاکت‌ها و کویل‌ها

| عنصر | کد | وضعیت |
|---|---|---|
| `[ X ]` کنتاکت باز | `TYPE=1` | verified |
| `[/ X ]` کنتاکت بسته | `TYPE=2` | verified |
| `( X )` کویل | `TYPE=13` | verified |
| `(S X)` ست | `TYPE=15` | verified |
| `(R X)` ریست | `TYPE=16` | verified |

## مقایسه‌ها

| عملگر | `SYMB` | `API_NUM` | وضعیت |
|---|---|---|---|
| مساوی | `=` | `-1` | verified |
| نامساوی | `<>` | `-1` | verified |
| کوچک‌تر | `<` | `-1` | verified |
| بزرگ‌تر | `>` | `-1` | verified |
| کوچک‌تر یا مساوی | `<=` | `-1` | verified |
| بزرگ‌تر یا مساوی | `>=` | `-1` | verified |

عملوندها می‌توانند متغیر یا عدد خام باشند (`1` = `K1`، `0` = `K0`). خود `K` در متن ذخیره نمی‌شود.

## دستورها

| دستور | `API_NUM` | گروه۱ / گروه۲ | وضعیت |
|---|---|---:|---|
| `MOV` | 28 | 1 / 1 | verified |
| `BMOV` | 38 | 2 / 1 | verified |
| `XCH` | 44 | 2 / 0 | verified |
| `ADD` | 60 | 2 / 1 | verified |
| `SUB` | 64 | 2 / 1 | verified |
| `MUL` | 68 | 2 / 1 | verified |
| `DIV` | 72 | 2 / 1 | verified |
| `INC` | 76 | 0 / 1 | verified |
| `DEC` | 80 | 0 / 1 | verified |
| `TMR` | 257 | 2 / 0 | verified |
| `CNT` | 258 | 2 / 0 | verified |

> «گروه۱ / گروه۲» یعنی تعداد عملوند در `TYPE=11` و `TYPE=12` (بخش ۳ب در `03-ladder-model.md`).
> برای هر دستور جدید ابتدا کالیبراسیون لازم است؛ `API_NUM` را حدس نزن.

## کنتاکت/ریست تایمر و کانتر

| سازه | کدگذاری | وضعیت |
|---|---|---|
| `[ T1 ]` / `[/ T1 ]` | `TYPE=1` / `TYPE=2` با `DEV_NAME=T1` | verified |
| `[ C1 ]` | `TYPE=1` با `DEV_NAME=C1` | verified |
| `(R T1)` / `(R C1)` | `TYPE=16` | verified |

## کد مدل PLC در هدر

فیلد `0x10` هدر بسته، مدل/خانوادهٔ PLC پروژه است. نقشهٔ کامل در
`catalog/plc-models.json` نگه‌داری می‌شود؛ خلاصهٔ کدهای تأییدشده از بسته‌های
ISPSoft 3.20:

| کد | سری | گروه |
|---:|---|---|
| 3 | DVP-EX | ES/EX/SS |
| 4 | DVP-ES/EC* | ES/EX/SS |
| 6 | DVP-SS | ES/EX/SS |
| 8 | DVP-ES2 | ES2/EX2 |
| 9 | DVP-EX2 | ES2/EX2 |
| 12 | DVP-SA | SA/SX/SC |
| 13 | DVP-EC3-8K | — |
| 14 | DVP-SX | SA/SX/SC |
| 15 | DVP-SS2 | SS2 |
| 16 | DVP-SX2 | SA2/SX2 |
| 17 | DVP-SA2 | SA2/SX2 |
| 18 | DVP-MC | — |
| 19 | DVP-SE | SE |
| 20 | DVP-EH | — |
| 21 | DVP-EH2 | EH2/SV |
| 22 | DVP-SC | SA/SX/SC |
| 23 | DVP-SV | EH2/SV |
| 24 | DVP-EH2-L | EH2/SV |
| 25 | DVP-EH3 | EH3/SV2 |
| 26 | DVP-SV2 | EH3/SV2 |
| 27 | DVP-EH3-L | EH3/SV2 |
| 29 | DVP-ES2-E | ES2/EX2 |
| 50 | DVP-SE2 | SE |

`*` کد `4` با برچسب ترکیبی `ES_EC` دیده شده است؛ معادل قطعی `DVP-ES` تنها نیست.
`DVP-ES3`, `DVP-ES3-TEC`, `DVP-EX3`, `DVP-SX3` و `DVP-SV3` در بسته‌های 3.20
دیده نشدند و `unresolved` هستند. هنگام ساخت، قالب را از همان پروژه/مدل بگیر
(`01-container-format.md`).

> `0x10` فقط هویت پروژه/سری را نشان می‌دهد. پشتیبانی دستور، فریمور و بازهٔ
> دستگاه را اثبات نمی‌کند؛ آن‌ها از کالیبراسیون و documentation جدا می‌آیند.

### Model scope و provenance

هر دستور در کاتالوگ یکی از این دو حالت را دارد:

- `model_scope: "not-recorded"` — هیچ محدودیت مدلی ثبت نشده است؛ این به معنی
  تأیید پشتیبانی روی همهٔ مدل‌ها نیست.
- `model_scope: "restricted"` + `models` + `models_source` + `models_confidence`.

برای چهار دستور `DIV16`, `DIV32`, `MUL16` و `MUL32` مقدارها:

```json
"models": ["EH3", "EH3L", "SV2"],
"min_firmware": "1.82",
"model_scope": "restricted",
"models_source": "manual",
"models_confidence": "documented"
```

این محدودیت از HELP/CHM آمده است، نه از کالیبراسیون همان مدل. `verified` بودن
encoding را نشان می‌دهد، نه پشتیبانی سخت‌افزاری مدل.

## ساختار شاخه

| فیلد | معنا |
|---|---|
| `TYPE=5` | پد عمودی (شاخهٔ کوتاه‌تر) |
| `TYPE=6` + `LNK_C` | تعداد شاخه‌های موازی |
| `TYPE=6` + `LNK_L` | `1 + تعداد TYPE=5` |

الگوریتم کامل در `03-ladder-model.md`.

## متغیرها

| Scope | مقدار اولیه در خروجی ISPSoft |
|---|---|
| `VAR_INPUT` | خالی |
| `VAR_OUTPUT` | `FALSE` / `0` |
| `VAR` | `FALSE` / `0` |
| `VAR_IN_OUT` | خالی (برای operandهای نوشتنی مثل `DXCH`/`ZRST` و بافرهای `SFTR`/`SFWR`/`DECO`) |

## نام‌های رزرو

- `E` و `F` در ISPSoft 3.22 رزرو هستند؛ برای متغیر استفاده نکن.
- طول شناسه حداکثر ۳۱ کاراکتر.

## افزودن عنصر جدید

1. عنصر را در `catalog/ispsoft-3.22.json` با `status: unknown` اضافه کن.
2. طبق `06-unknown-element-protocol.md` از کاربر کالیبراسیون بگیر.
3. پس از تأیید، وضعیت را `verified` کن، مستندات این فایل و `03-ladder-model.md` را به‌روزرسانی کن و یک نمونهٔ رگرسیون به `samples/` اضافه کن.

## 2026-10-28 — DVP calibration additions

| دستور | `API_NUM` | گروه۱ / گروه۲ | وضعیت |
|---|---|---:|---|
| `DMOV` | 30 | 1 / 1 | verified |
| `CML` / `DCML` | 34 / 36 | 1 / 1 | verified |
| `NEG` / `DNEG` | 96 / 98 | 0 / 1 | verified |
| `SWAP` / `DSWAP` | 366 / 368 | 1 / 0 | verified |
| `DADD` / `DSUB` / `DMUL` | 62 / 66 / 70 | 2 / 1 | verified |
| `DDIV` | 74 | 2 / 1 | verified — `ARRAY[2] OF DWORD` (۴ word) |
| `DINC` / `DDEC` | 78 / 82 | 0 / 1 | verified |
| `DIV16` / `DIV32` | 16 / 18 | 2 / 1 | verified — API 115، فقط quotient |
| `WAND` / `DAND` | 84 / 86 | 2 / 1 | verified |
| `WOR` / `DOR` | 88 / 90 | 2 / 1 | verified |
| `WXOR` / `DXOR` | 92 / 94 | 2 / 1 | verified |
| `BCD` / `BIN` | 48 / 52 | 1 / 1 | verified |
| `ABS` / `DABS` | 243 / 245 | 1 / 0 | verified |
| `SQR` / `DSQR` | 151 / 153 | 1 / 1 | verified |
| `BON` / `DBON` | 140 / 142 | 2 / 1 | verified — مقصد محلی BOOL |
| `CMP` / `ZCP` | 20 / 24 | 2 / 1 و 3 / 1 | verified — `ARRAY[3] OF BOOL` |
| `PLS` / `PLF` / `ALT` | 250 / 261 / 190 | 0 / 1 | verified — مقصد محلی BOOL |

| عنصر | کدگذاری | وضعیت |
|---|---|---|
| `[↑ X ]` (LDP) | `TYPE=3` + `DEV_NAME=X` | verified |
| `[↓ X ]` (LDF) | `TYPE=4` + `DEV_NAME=X` | verified |
| `INV` | `TYPE=26` + `DEV_NAME=???`؛ عرض ۰ روی سیم | verified |
| FB call | `TYPE=11` + `TYPE=8 SYMB/DEV_NAME/API_NUM=-1` + `TYPE=12` + `TYPE=7` | verified — `CAL_PRG_FB_CALL`/`CAL_PRG_MULTI` |
| parallel output merge | `TYPE=29` + `LNK_C`/`LNK_L` در OUTLINK | verified — `CAL_PRG_MULTI#NET3/4` |
| `EI` | `TYPE=9` + `SYMB=EI` + `API_NUM=4` | verified — Program-only |

## آرایه‌ها

- `ARRAY [n] OF TYPE` با ایندکس ۰..n-1؛ مثلاً `ARRAY [8] OF WORD`.
- `ARRAY [a..b] OF TYPE` نیز پذیرفته می‌شود.
- operandهای indexed مثل `Wi_Buf[0]` در `.src` دست‌نخورده ذخیره می‌شوند.
- مقصدهای آرایه‌ای: `DDIV` → `ARRAY[2] OF DWORD`، `CMP`/`ZCP` → `ARRAY[3] OF BOOL`.
- `New-FbVar ... 'ARRAY [2] OF DWORD' ... ''` مقدار اولیهٔ خالی را حفظ می‌کند.

## 2026-10-28 — P1/P2 calibration additions (CAL_DCMP_DZCP / CAL_DXCH_DBCD / CAL_MUL_DIV / CAL_RANGE / CAL_TABLE)

| دستور | `API_NUM` | گروه۱ / گروه۲ | وضعیت | نکته |
|---|---|---:|---|---|
| `DCMP` / `DZCP` | 22 / 26 | 2 / 1 و 3 / 1 | verified | `ARRAY[3] OF BOOL` |
| `DBCD` / `DBIN` | 50 / 54 | 1 / 1 | verified | مقصد `DWORD` |
| `MUL16` / `MUL32` | 12 / 14 | 2 / 1 | verified | API 114؛ `WORD`/`DWORD`؛ EH3/EH3L/SV2 ≥ 1.82 |
| `SMOV` | 32 | 4 / 1 | verified | گروه۱ = `S,m1,m2,n`؛ گروه۲ = `D` |
| `FMOV` | 40 | 2 / 1 | verified | `n=1` اسکالر؛ `n>1` نیازمند `ARRAY[n] OF WORD` |
| `SFWR` | 124 | 2 / 1 | verified | پشته `ARRAY[n] OF WORD` |
| `SFRD` | 126 | 2 / 1 | verified | پشته `ARRAY[n] OF WORD`، مقصد اسکالر |
| `ENCO` | 134 | 2 / 1 | verified | `S` یک `WORD`، `D` اسکالر |
| `SUM` | 136 | 1 / 1 | verified | مجموع بیت‌های ON، نه بازه |
| `DSUM` | 138 | 1 / 1 | verified | نسخهٔ ۳۲بیتی `SUM` |
| `MEAN` | 144 | 2 / 1 | verified | `S` بازهٔ `n` کلمه‌ای، `D` اسکالر |
| `DMEAN` | 146 | 2 / 1 | verified | `S` بازهٔ `n` دتای ۳۲بیتی، `D` اسکالر |
| `DXCH` | 46 | 2 / 0 | verified | `CAL_DXCH_DBCD_V2#NET1`: دو `VAR_IN_OUT` DWORD |
| `DFMOV` | 42 | 2 / 1 | verified | `CAL_RANGE_V2#NET3`: `ARRAY[3] OF DWORD` با `n=3` |
| `ZRST` | 130 | 2 / 0 | verified | `CAL_RANGE_V2#NET4/5`: بازهٔ writable |
| `SFTR` / `SFTL` | 116 / 118 | 3 / 1 | verified | `CAL_TABLE_V2#NET1/2`: منبع اسکالر BOOL |
| `WSFR` / `WSFL` | 120 / 122 | 3 / 1 | verified | `CAL_TABLE_V2#NET3/4`: منبع اسکالر WORD |
| `DECO` | 132 | 2 / 1 | verified | `CAL_TABLE_V2#NET7`: `ARRAY[16] OF BOOL` با `n=4` |

### ترتیب `.src` (مهم)

برای `SMOV`, `FMOV`, `DFMOV`, `SFTR`, `SFTL`, `WSFR`, `WSFL`, `SFWR`,
`SFRD`, `DECO`, `ENCO`, `MEAN`, `DMEAN` پارامتر `n`/`n1`/`n2` در
`TYPE=11` و **قبل از** مقصد در `TYPE=12` قرار می‌گیرد. ترتیب نقش‌های HELP
مبنای `LdInst` نیست.

### HELP

- صفحهٔ `DFMOV` در CHM نسخهٔ 3.20 وجود ندارد.
- `DXCH`, `DBCD`, `DBIN`, `DSUM`, `DMEAN` و بیشتر D-variantها صفحهٔ مستقیم
  ندارند؛ از دستور پایه یا نمونهٔ واقعی استنتاج شده‌اند. `DCMP`/`DZCP` صفحهٔ
  مستقیم دارند.
- صفحهٔ `MUL` برچسب‌های operand را اشتباه نوشته است.
- صفحهٔ `DIV16/32` در مورد quotient/remainder متناقض است؛ روی CPU هدف تأیید شود.
- `SUM` مجموع بیت‌های ON یک کلمه است، نه مجموع یک بازه.
- `MUL`, `DIV`, `BMOV` با نمونهٔ `CAL_MUL_DIV_API22` و `CAL_BMOV_ARRAY` کالیبره
  شدند: `MUL` مقصد اسکالر ۳۲بیتی، `DIV` آرایهٔ `[2] OF WORD` یا `DWORD`، و
  `BMOV` فقط یک خانهٔ `WORD` (`DEST[index]`) یا اسکالر `WORD` وقتی `n=1`.
- `BMOV`: گروه ۱ در `.src` برابر `S,N` و گروه ۲ برابر `D` است (نه `S,D > N`).
  نمونهٔ قدیمی `CAL_TMRCNT` با ترتیب `W1,W2 > K2` در واقع `S=W1, N=W2, D=K2`
  بود؛ تقسیم درست با `CAL_BMOV_ARRAY` اثبات شد.

## Derived help metadata (P0–P3, 2026-10-29)

سه فایل مشتق‌شده از CHM در `catalog/` قرار دارند و **منبع کالیبراسیون نیستند**:

| فایل | محتوا | استفاده |
|---|---|---|
| `help-index.json` | ۵۰ صفحهٔ دقیق: نوع داده، Device Range و مجاز بودن ثابت هر operand | گیت نوع/ثابت منبع را بررسی می‌کند |
| `special-registers.json` | ۱۰۷ رجیستر M/D: آدرس، گروه، توضیح کوتاه، مدل‌ها | ابزار `lookup_special_register` |
| `device-ranges.json` | بازهٔ خلاصهٔ `X/Y/M/S/T/C/D` برای ۸ گروه + `models` | هشدار advisory اندازهٔ آرایه و مرجع گروه |
| `plc-models.json` | کد هدر `0x10`، مدل، گروه، aliasها و fixture | resolve کردن `targetCpu` و محدودیت مدل |

تولید مجدد (dev-only):

```powershell
node scripts/Extract-IspsoftHelp.mjs --toolkit <path>
```

قواعد:

- `API_NUM`, `TYPE`, `SYMB`, `group1/group2` و وضعیت `verified` فقط از
  کالیبراسیون `.FBU/.src` می‌آیند؛ CHM فقط documentation است.
- ۱۸ دستور با `help_status: inferred|missing` (عمدتاً D-variant) در
  `help-index.json` نیستند؛ برای آن‌ها گیت فقط بررسی‌های قبلی را انجام می‌دهد.
- رجیسترهای خاص داخل FB ممنوع‌اند؛ مقدار آن‌ها باید از برنامهٔ اصلی به‌عنوان
  `VAR_INPUT` به FB برسد.
- `device-ranges.json` فقط advisory است؛ memory mapping نمونهٔ FB به پروژه
  بستگی دارد و نباید hard limit شود.

## 2026-12-07 — P-variant batch 1 (26 instructions)

این ۲۶ نسخهٔ pulse (P) از دستورهای verified در ISPSoft 3.25 روی **DVP-ES2**
ایمپورت و کامپایل شدند. تعریف و بستهٔ آن‌ها در
`calibration/CAL_API_PVARS_A.*` و `calibration/CAL_API_PVARS_B.*` است.
`API_NUM` شمارهٔ داخلی `.src` است؛ `Delta API` شمارهٔ کلاسیک است که ISPSoft در
UI نشان می‌دهد (برای P-variant با پایه یکسان است).

| دستور | API_NUM | Delta API | دستور | API_NUM | Delta API |
|---|---:|---:|---|---:|---:|
| MOVP | 29 | 12 | DBINP | 55 | 19 |
| DMOVP | 31 | 12 | CMPP | 21 | 10 |
| SMOVP | 33 | 13 | DCMPP | 23 | 10 |
| CMLP | 35 | 14 | ZCPP | 25 | 11 |
| DCMLP | 37 | 14 | DZCPP | 27 | 11 |
| BMOVP | 39 | 15 | ADDP | 61 | 20 |
| FMOVP | 41 | 16 | DADDP | 63 | 20 |
| DFMOVP | 43 | 16 | SUBP | 65 | 21 |
| XCHP | 45 | 17 | DSUBP | 67 | 21 |
| DXCHP | 47 | 17 | MULP | 69 | 22 |
| BCDP | 49 | 18 | DMULP | 71 | 22 |
| DBCDP | 51 | 18 | DIVP | 73 | 23 |
| BINP | 53 | 19 | DDIVP | 75 | 23 |

Split و policy هر P-variant از پایه‌اش کلون شده است: `SMOVP` مثل `SMOV`
(`S,m1,m2,n > D`)، `BMOVP/FMOVP/DFMOVP` با `n=1`، `XCHP/DXCHP` in-place،
`CMPP/ZCPP` با `ARRAY[3] OF BOOL` و `DIVP/DDIVP` با `ARRAY[2]`.

## 2026-12-07 — P-variant batch 2 (25 instructions)

این ۲۵ نسخهٔ pulse دیگر هم در ISPSoft 3.25 روی **DVP-ES2** ایمپورت و کامپایل
شدند. تعریف و بسته: `calibration/CAL_API_PVARS_C.*` و
`calibration/CAL_API_PVARS_D.*`.

| دستور | API_NUM | Delta API | دستور | API_NUM | Delta API |
|---|---:|---:|---|---:|---:|
| INCP | 77 | 24 | SUMP | 137 | 43 |
| DINCP | 79 | 24 | DSUMP | 139 | 43 |
| DECP | 81 | 25 | BONP | 141 | 44 |
| DDECP | 83 | 25 | DBONP | 143 | 44 |
| WANDP | 85 | 26 | SQRP | 152 | 48 |
| DANDP | 87 | 26 | DSQRP | 154 | 48 |
| WORP | 89 | 27 | ALTP | 191 | 66 |
| DORP | 91 | 27 | ABSP | 244 | 87 |
| WXORP | 93 | 28 | DABSP | 246 | 87 |
| DXORP | 95 | 28 | SWAPP | 367 | 147 |
| NEGP | 97 | 29 | DSWAPP | 369 | 147 |
| DNEGP | 99 | 29 | DECOP | 133 | 41 |
|  |  |  | ENCOP | 135 | 42 |

`DECOP` با `ARRAY[16] OF BOOL` و `n=4`، `ENCOP` با مقصد `WORD`، و
`ABSP/DABSP/SWAPP/DSWAPP/NEGP/DNEGP/INCP/…` به‌صورت in-place نوشته شده‌اند.

**F5 (2026-12-08):** برای `INCP/DINCP/DECP/DDECP/NEGP/DNEGP` در `.src` کالیبره
`D` در group1 (`TYPE=11`) است و group2 خالی است؛ کاتالوگ اکنون
`split=[1,0]`، `group1=[D]`، `group2=[]` و `destination: in-place` را ثبت می‌کند.
`.api` وندور `D` را output (0/1) اعلام می‌کند؛ `Extract-IspsoftApi.mjs` با یک
`group_override` مستند، کاتالوگ API مشتق‌شده را با `.src` کالیبره هم‌راستا
می‌کند و `Validate-IspsoftApi.mjs` شش override را صریح گزارش می‌دهد.

## 2026-12-07 — P-variant batch 3 (9 instructions)

آخرین گروه P-variantها (آرایه‌ای/شیفتی) هم در ISPSoft 3.25 روی **DVP-ES2**
ایمپورت و کامپایل شد. فایل: `calibration/CAL_API_PVARS_E.*`.

| دستور | API_NUM | Delta API |
|---|---:|---:|
| SFTRP | 117 | 34 |
| SFTLP | 119 | 35 |
| WSFRP | 121 | 36 |
| WSFLP | 123 | 37 |
| SFWRP | 125 | 38 |
| SFRDP | 127 | 39 |
| ZRSTP | 131 | 40 |
| MEANP | 145 | 45 |
| DMEANP | 147 | 45 |

`ShiftArray` = `ARRAY[16] OF BOOL`، `WShiftArray` = `ARRAY[16] OF WORD`،
`StackArray` = `ARRAY[512] OF WORD`، `ZRSTP` روی `ARRAY[8] OF DWORD` و
`MEANP/DMEANP` روی آرایه‌های ۲۵۶/۱۲۸ عنصری. با این batch، مجموعهٔ P-variantهای
verified کامل شد (به‌جز `MUL16P/MUL32P/DIV16P/DIV32P` که محدودیت سخت‌افزاری
EH3/SV2 دارند).

## 2026-12-07 — Phase 0 derived (7 instructions)

این ۷ دستور در بستهٔ Phase 0 ایمپورت و کامپایل شدند و اکنون verified هستند.

| دستور | API_NUM | Delta API | نوع | شاهد |
|---|---:|---:|---|---|
| ROR | 100 | 30 | FB، in-place | `CAL_API_PILOT_FB_DERIVED.FBU#NET2` |
| ROL | 104 | 31 | FB، in-place | `...#NET3` |
| FLT | 155 | 49 | FB، WORD→REAL | `...#NET4` |
| INT | 320 | 129 | FB، REAL→WORD | `...#NET5` |
| MODRW | 378 | 150 | Program | `CAL_API_PILOT_PRG_DERIVED.MPU#NET2` |
| CMPT | 56 | 205 | Program؛ خروجی T/C/D/KnS/KnY/KnM | `...#NET3` |
| PLSY | 169 | 57 | Program؛ خروجی Y | `...#NET4` |

`CMPT` با `D20` کامپایل شد و `M` برای خروجی مجاز نیست. `PLSY` فقط `Y` را
می‌پذیرد. `MODRW`/`CMPT`/`PLSY` در FB ممنوع‌اند (`fb_safe=false`).

## 2026-12-07 — Float/math batch (34 instructions)

۳۴ دستور float/math در دو بستهٔ FB روی **DVP-ES2** ایمپورت و کامپایل شد.
همهٔ عملوندها متغیر محلی FB هستند (`REAL`/`DWORD`). فایل‌ها:
`calibration/CAL_API_FLOAT_A.*` (۱۸ شبکه) و `calibration/CAL_API_FLOAT_B.*`
(۱۶ شبکه). گیت `.api` برای هر دو گروه operand اعمال می‌شود.

### CAL_API_FLOAT_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DFLT | 157 | 49 | DWORD→REAL | `CAL_API_FLOAT_A.FBU#NET1` |
| DFLTP | 158 | 49 | DWORD→REAL (P) | `...#NET2` |
| DINT | 322 | 129 | REAL→DWORD | `...#NET3` |
| DINTP | 323 | 129 | REAL→DWORD (P) | `...#NET4` |
| DEADD | 302 | 120 | REAL,REAL→REAL | `...#NET5` |
| DEADDP | 303 | 120 | REAL,REAL→REAL (P) | `...#NET6` |
| DESUB | 304 | 121 | REAL,REAL→REAL | `...#NET7` |
| DESUBP | 305 | 121 | REAL,REAL→REAL (P) | `...#NET8` |
| DEMUL | 306 | 122 | REAL,REAL→REAL | `...#NET9` |
| DEMULP | 307 | 122 | REAL,REAL→REAL (P) | `...#NET10` |
| DEDIV | 308 | 123 | REAL,REAL→REAL | `...#NET11` |
| DEDIVP | 309 | 123 | REAL,REAL→REAL (P) | `...#NET12` |
| DEXP | 310 | 124 | REAL→REAL | `...#NET13` |
| DEXPP | 311 | 124 | REAL→REAL (P) | `...#NET14` |
| DLN | 312 | 125 | REAL→REAL | `...#NET15` |
| DLNP | 313 | 125 | REAL→REAL (P) | `...#NET16` |
| DLOG | 314 | 126 | REAL,REAL→REAL | `...#NET17` |
| DLOGP | 315 | 126 | REAL,REAL→REAL (P) | `...#NET18` |

### CAL_API_FLOAT_B

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DESQR | 316 | 127 | REAL→REAL | `CAL_API_FLOAT_B.FBU#NET1` |
| DESQRP | 317 | 127 | REAL→REAL (P) | `...#NET2` |
| DPOW | 318 | 128 | REAL,REAL→REAL | `...#NET3` |
| DPOWP | 319 | 128 | REAL,REAL→REAL (P) | `...#NET4` |
| DSIN | 324 | 130 | REAL→REAL | `...#NET5` |
| DSINP | 325 | 130 | REAL→REAL (P) | `...#NET6` |
| DCOS | 326 | 131 | REAL→REAL | `...#NET7` |
| DCOSP | 327 | 131 | REAL→REAL (P) | `...#NET8` |
| DTAN | 328 | 132 | REAL→REAL | `...#NET9` |
| DTANP | 329 | 132 | REAL→REAL (P) | `...#NET10` |
| DASIN | 330 | 133 | REAL→REAL | `...#NET11` |
| DASINP | 331 | 133 | REAL→REAL (P) | `...#NET12` |
| DACOS | 332 | 134 | REAL→REAL | `...#NET13` |
| DACOSP | 333 | 134 | REAL→REAL (P) | `...#NET14` |
| DATAN | 334 | 135 | REAL→REAL | `...#NET15` |
| DATANP | 335 | 135 | REAL→REAL (P) | `...#NET16` |

`DCOSP` تنها ناهنجاری `.api` است: خروجی در `ES2.api` از نوع `DWORD` اعلام
شده، ولی بستهٔ کالیبره‌شده مانند `DCOS` از `REAL` استفاده می‌کند و ISPSoft آن
را بدون خطا پذیرفت. برای `DFLT/DFLTP` سیاست منبع `scalar-dword` ثبت شد؛ برای
منابع `REAL` سیاست `source` وجود ندارد و نوع با قاعدهٔ operand در `.api`
بررسی می‌شود.

سیاست مقصد این دستورها `local-real` است (نه `local-scalar`): مقصد باید یک
`REAL` اسکالر یا یک عنصر آرایه باشد. این سیاست در گیت اضافه شد تا `FLT` و
دستورهای float/math با خروجی `REAL` رد نشوند؛ `local-scalar` با
`width_bits=32` فقط `DWORD/DINT` را می‌پذیرد.

## 2026-12-07 — استاندارد اسکالر (۲۰ دستور)

۲۰ دستور standard scalar در دو بستهٔ ۱۰ شبکه‌ای روی **DVP-ES2** ایمپورت و
کامپایل شد. همهٔ عملوندها متغیر محلی FB هستند. فایل‌ها:
`calibration/CAL_API_SCALAR_A.*` و `calibration/CAL_API_SCALAR_B.*`.

### CAL_API_SCALAR_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| FLTP | 156 | 49 | WORD→REAL (P) | `CAL_API_SCALAR_A.FBU#NET1` |
| INTP | 321 | 129 | REAL→WORD (P) | `...#NET2` |
| SCAL | 394 | 202 | WORD,WORD,WORD→WORD | `...#NET3` |
| SCALP | 395 | 202 | WORD,WORD,WORD→WORD (P) | `...#NET4` |
| MMOV | 401 | 176 | WORD→DWORD | `...#NET5` |
| MMOVP | 402 | 176 | WORD→DWORD (P) | `...#NET6` |
| SEGD | 205 | 73 | WORD→WORD | `...#NET7` |
| SEGDP | 206 | 73 | WORD→WORD (P) | `...#NET8` |
| RAND | 382 | 154 | WORD,WORD→WORD | `...#NET9` |
| RANDP | 383 | 154 | WORD,WORD→WORD (P) | `...#NET10` |

### CAL_API_SCALAR_B

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| GRY | 384 | 170 | WORD→WORD | `CAL_API_SCALAR_B.FBU#NET1` |
| GRYP | 385 | 170 | WORD→WORD (P) | `...#NET2` |
| DGRY | 386 | 170 | DWORD→DWORD | `...#NET3` |
| DGRYP | 387 | 170 | DWORD→DWORD (P) | `...#NET4` |
| GBIN | 388 | 171 | WORD→WORD | `...#NET5` |
| GBINP | 389 | 171 | WORD→WORD (P) | `...#NET6` |
| DGBIN | 390 | 171 | DWORD→DWORD | `...#NET7` |
| DGBINP | 391 | 171 | DWORD→DWORD (P) | `...#NET8` |
| DRAND | 403 | 154 | WORD,WORD→WORD | `...#NET9` |
| DRANDP | 404 | 154 | WORD,WORD→WORD (P) | `...#NET10` |

`DRAND/DRANDP` با اینکه پیشوند `D` دارند، در `ES2.api` هر دو ورودی و خروجی
`WORD` هستند و بسته مطابق همان اعلام ساخته شد؛ ایمپورت ISPSoft آن را پذیرفت.
`SEGD` در `.api` خروجی `M` ندارد و بسته از متغیر محلی `WORD` استفاده می‌کند.
برای `SCAL/RAND/DRAND` که چند منبع دارند سیاست `source` ثبت نشد؛ نوع همهٔ
منابع با قاعدهٔ operand در `.api` بررسی می‌شود.

## 2026-12-07 — چرخش درجا (۱۴ دستور)

۱۴ دستور چرخش درجا در دو بستهٔ FB روی **DVP-ES2** ایمپورت و کامپایل شد.
عملوند `D` از نوع `VAR_IN_OUT` است و شبکه خروجی جداگانه ندارد؛ `n` یک ثابت
است. فایل‌ها: `calibration/CAL_API_ROT_A.*` (۶ شبکه) و
`calibration/CAL_API_ROT_B.*` (۸ شبکه).

### CAL_API_ROT_A

| دستور | `API_NUM` | Delta API | عرض | شاهد |
|---|---:|---:|---:|---|
| RORP | 101 | 30 | 16 | `CAL_API_ROT_A.FBU#NET1` |
| DROR | 102 | 30 | 32 | `...#NET2` |
| DRORP | 103 | 30 | 32 | `...#NET3` |
| ROLP | 105 | 31 | 16 | `...#NET4` |
| DROL | 106 | 31 | 32 | `...#NET5` |
| DROLP | 107 | 31 | 32 | `...#NET6` |

### CAL_API_ROT_B

| دستور | `API_NUM` | Delta API | عرض | شاهد |
|---|---:|---:|---:|---|
| RCR | 108 | 32 | 16 | `CAL_API_ROT_B.FBU#NET1` |
| RCRP | 109 | 32 | 16 | `...#NET2` |
| DRCR | 110 | 32 | 32 | `...#NET3` |
| DRCRP | 111 | 32 | 32 | `...#NET4` |
| RCL | 112 | 33 | 16 | `...#NET5` |
| RCLP | 113 | 33 | 16 | `...#NET6` |
| DRCL | 114 | 33 | 32 | `...#NET7` |
| DRCLP | 115 | 33 | 32 | `...#NET8` |

سیاست مقصد `in-place` است و `split=[2,0]`؛ شبکه هیچ `TYPE=12` با operand
ندارد. `RCR/RCL` و نسخه‌های `D` آن‌ها از بیت سرریز `M1022` به‌صورت داخلی
استفاده می‌کنند، ولی operand سراسری ندارند. `ANR/ANRP` (ریست آلارم) و
`REF/REFP/REFF/REFFP` (I/O و فیلتر ورودی) چون به دستگاه سراسری وابسته‌اند در
این batch نیستند و به batchهای Program/communication منتقل شدند.

## 2026-12-07 — آرایه/زمان (۱۸ دستور)

۱۸ دستور آرایه/زمان در دو بستهٔ FB روی **DVP-ES2** ایمپورت و کامپایل شد.
همهٔ آرایه‌ها محلی‌اند. فایل‌ها: `calibration/CAL_API_ARRAY_A.*` (۸ شبکه) و
`calibration/CAL_API_ARRAY_B.*` (۱۰ شبکه).

### CAL_API_ARRAY_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DECMP | 290 | 110 | REAL,REAL→BOOL[3] | `CAL_API_ARRAY_A.FBU#NET1` |
| DECMPP | 291 | 110 | REAL,REAL→BOOL[3] (P) | `...#NET2` |
| DEZCP | 292 | 111 | REAL,REAL,REAL→BOOL[3] | `...#NET3` |
| DEZCPP | 293 | 111 | REAL,REAL,REAL→BOOL[3] (P) | `...#NET4` |
| TCMP | 430 | 160 | WORD×3,WORD[3]→BOOL[3] | `...#NET5` |
| TCMPP | 431 | 160 | WORD×3,WORD[3]→BOOL[3] (P) | `...#NET6` |
| TZCP | 432 | 161 | WORD[3]×3→BOOL[3] | `...#NET7` |
| TZCPP | 433 | 161 | WORD[3]×3→BOOL[3] (P) | `...#NET8` |

### CAL_API_ARRAY_B

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| TADD | 434 | 162 | WORD[3],WORD[3]→WORD[3] | `CAL_API_ARRAY_B.FBU#NET1` |
| TADDP | 435 | 162 | WORD[3],WORD[3]→WORD[3] (P) | `...#NET2` |
| TSUB | 436 | 163 | WORD[3],WORD[3]→WORD[3] | `...#NET3` |
| TSUBP | 437 | 163 | WORD[3],WORD[3]→WORD[3] (P) | `...#NET4` |
| SCLP | 396 | 203 | WORD,WORD[4]→WORD | `...#NET5` |
| SCLPP | 397 | 203 | WORD,WORD[4]→WORD (P) | `...#NET6` |
| DSCLP | 398 | 203 | DWORD,DWORD[4]→DWORD | `...#NET7` |
| DSCLPP | 399 | 203 | DWORD,DWORD[4]→DWORD (P) | `...#NET8` |
| TRD | 438 | 166 | →WORD[7] | `...#NET9` |
| TRDP | 439 | 166 | →WORD[7] (P) | `...#NET10` |

سه سیاست مقصد استفاده شد: `array-3-bool` (مقایسه‌ها)، `array-3-word`
(جمع/تفریق زمان) و `array-7-word` (خواندن RTC). `array-3-word` و
`array-7-word` در گیت اضافه شدند؛ `array-3-bool` از قبل وجود داشت. `TRD`
بدون operand ورودی فقط آرایهٔ ۷ کلمه‌ای RTC را می‌خواند. `TWR/TWRP` (نوشتن
RTC)، `SEGL/PR`، `PID/DPID`، `DHSZ/SPD`، `TKY/HKY`، `FTC`، `HOUR/DHOUR` و
`DMVRW/GPWM` به‌خاطر Y/M/S، نوشتن سراسری یا آرایه‌های بزرگ در این batch
نیستند.

## 2026-12-07 — کنترل و تایمر/کانتر Program-only (۸ دستور)

۸ دستور Program-only در دو بستهٔ MPU روی **DVP-ES2** ایمپورت و کامپایل شد.
این دستورها در FB ممنوع‌اند (`fb_safe=false`، `banned_in_fb=true`،
`program_only=true`). فایل‌ها: `calibration/CAL_API_CTRL.*` (۶ شبکه) و
`calibration/CAL_API_TMR2.*` (۳ شبکه).

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DI | 5 | 5 | بدون operand | `CAL_API_CTRL.MPU#NET1` |
| WDT | 6 | 7 | بدون operand | `...#NET2` |
| WDTP | 7 | 7 | بدون operand (P) | `...#NET3` |
| FOR | 8 | 8 | WORD→in-place | `...#NET4` |
| NEXT | 9 | 9 | بدون operand | `...#NET6` |
| DCNT | 259 | 97 | COUNTER,DWORD→in-place | `CAL_API_TMR2.MPU#NET1` |
| ANS | 148 | 46 | TIMER,m→BIT | `...#NET2` |
| STMR | 189 | 65 | TIMER,m→BOOL[4] | `...#NET3` |

`DI`/`FOR`/`NEXT` در ISPSoft مستقیماً به شبکه وصل می‌شوند و contact ورودی
نمی‌پذیرند؛ encoder اکنون برای این‌ها root link خالی می‌سازد. `DCNT` فقط روی
باند شمارندهٔ ۳۲بیتی (`C200~C255`) کار می‌کند، بنابراین با `C200` کالیبره شد.
`ANS` روی ES2 با `S0` رد شد و با `S999` (باند آلارم) کامپایل شد. `STMR` از
`array-4-bool` استفاده می‌کند.

طبق `catalog/instruction-families.csv` (منبع رسمی خانواده‌ها)، `XCMP`
(API 315) و `YOUT` (API 316) فقط در ستون‌های **SA2، SE و SX2** علامت دارند و
برای ES2 نیستند؛ بنابراین از این batch حذف شدند. `CJ/CJP` در همهٔ خانواده‌ها
مجازند ولی encoder هنوز عنصر pointer/label برای `P` ندارد.

## 2026-12-07 — ریاضی REAL روی R (۱۶ دستور)

۱۶ دستور REAL (خانوادهٔ R) در دو بستهٔ FB هشت‌شبکه‌ای روی **DVP-ES2** ایمپورت
و کامپایل شد. همهٔ operandها `REAL` محلی‌اند. فایل‌ها:
`calibration/CAL_API_RMATH_A.*` و `calibration/CAL_API_RMATH_B.*`.

### CAL_API_RMATH_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DRAD | 294 | 116 | REAL→REAL | `CAL_API_RMATH_A.FBU#NET1` |
| DRADP | 295 | 116 | REAL→REAL (P) | `...#NET2` |
| DDEG | 296 | 117 | REAL→REAL | `...#NET3` |
| DDEGP | 297 | 117 | REAL→REAL (P) | `...#NET4` |
| DEBCD | 298 | 118 | REAL→REAL | `...#NET5` |
| DEBCDP | 299 | 118 | REAL→REAL (P) | `...#NET6` |
| DEBIN | 300 | 119 | REAL→REAL | `...#NET7` |
| DEBINP | 301 | 119 | REAL→REAL (P) | `...#NET8` |

### CAL_API_RMATH_B

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DADDR | 344 | 172 | REAL,REAL→REAL | `CAL_API_RMATH_B.FBU#NET1` |
| DADDRP | 345 | 172 | REAL,REAL→REAL (P) | `...#NET2` |
| DSUBR | 346 | 173 | REAL,REAL→REAL | `...#NET3` |
| DSUBRP | 347 | 173 | REAL,REAL→REAL (P) | `...#NET4` |
| DMULR | 348 | 174 | REAL,REAL→REAL | `...#NET5` |
| DMULRP | 349 | 174 | REAL,REAL→REAL (P) | `...#NET6` |
| DDIVR | 350 | 175 | REAL,REAL→REAL | `...#NET7` |
| DDIVRP | 351 | 175 | REAL,REAL→REAL (P) | `...#NET8` |

مقصد این دستورها `local-real` با `width_bits=32` است. چون گیت سیاست
`scalar-real` برای منبع ندارد، فیلد `source` ثبت نشد و نوع `REAL` با قاعدهٔ
operand در `.api` بررسی می‌شود. `DMOVR/DMOVRP` وارد نشدند چون ورودی آن‌ها
فقط `R` است و متغیر محلی FB جایگزین مطمئنی برای آن نیست.

## 2026-12-07 — ارتباطات/positioning Program-only (۱۶ دستور)

۱۶ دستور Program-only در دو بستهٔ MPU روی **DVP-ES2** ایمپورت و کامپایل شد.
`fb_safe=false` و `program_only=true`. فایل‌ها:
`calibration/CAL_API_COMM_A.*` (۸ شبکه) و `calibration/CAL_API_COMM_B.*`
(۸ شبکه).

### CAL_API_COMM_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| TO | 224 | 79 | 4 ورودی، بدون خروجی | `CAL_API_COMM_A.MPU#NET1` |
| TOP | 225 | 79 | 4 ورودی، بدون خروجی (P) | `...#NET2` |
| DTO | 226 | 79 | 4 ورودی، بدون خروجی | `...#NET3` |
| DTOP | 227 | 79 | 4 ورودی، بدون خروجی (P) | `...#NET4` |
| MODRD | 270 | 100 | 3 ورودی، بدون خروجی | `...#NET5` |
| MODWR | 271 | 101 | 3 ورودی، بدون خروجی | `...#NET6` |
| PRUN | 229 | 81 | `K4M0→K4M10` | `...#NET7` |
| PRUNP | 230 | 81 | `K4M0→K4M10` (P) | `...#NET8` |

### CAL_API_COMM_B

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DHSCS | 165 | 53 | DWORD,C→BIT | `CAL_API_COMM_B.MPU#NET1` |
| DHSCR | 166 | 54 | DWORD,C→BIT | `...#NET2` |
| PWM | 171 | 58 | WORD,WORD→Y | `...#NET3` |
| PLSR | 172 | 59 | WORD×3→Y | `...#NET4` |
| DPLSR | 173 | 59 | DWORD×3→Y | `...#NET5` |
| DPLSY | 170 | 57 | DWORD×2→Y | `...#NET6` |
| DPRUN | 231 | 81 | `K4M0→K4M10` | `...#NET7` |
| DPRUNP | 232 | 81 | `K4M0→K4M10` (P) | `...#NET8` |

در `.src` ثابت‌ها به‌صورت عددی (`0`, `1`, `1000`) نوشته می‌شوند، نه `K0`.
`PRUN/DPRUN` به‌جای `M0` از گروه بیتی `K4M0` استفاده می‌کنند. `FROM` و `RS`
در این batch نیامدند. Tier-0 (۲۰۲۶-۱۲-۰۸) نشان داد `.src` از ترتیب اعلان
`.api` پیروی می‌کند و probe `CAL_API_INTERLEAVED_A/B` همین را تأیید کرد؛ این
دو در batch `CAL_API_INTERLEAVED_E` verified شدند.

## 2026-12-07 — ماتریس بیتی/جدول/ماسک Program-only (۱۵ دستور)

۱۵ دستور Program-only در دو بستهٔ MPU روی **DVP-ES2** ایمپورت و کامپایل شد.
`fb_safe=false` و `program_only=true`. فایل‌ها:
`calibration/CAL_API_MATRIX_A.*` (۸ شبکه) و `calibration/CAL_API_MATRIX_B.*`
(۷ شبکه).

### CAL_API_MATRIX_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| MCMP | 460 | 185 | `K4M0,K4M10,4→K4M20` | `CAL_API_MATRIX_A.MPU#NET1` |
| MCMPP | 461 | 185 | همان (P) | `...#NET2` |
| MBRD | 462 | 186 | `K4M0,4→K4M20` | `...#NET3` |
| MBRDP | 463 | 186 | همان (P) | `...#NET4` |
| MBWR | 464 | 187 | `K4M20,4→K4M0` | `...#NET5` |
| MBWRP | 465 | 187 | همان (P) | `...#NET6` |
| MBC | 470 | 190 | `K4M0,4→K4M20` | `...#NET7` |
| MBCP | 471 | 190 | همان (P) | `...#NET8` |

### CAL_API_MATRIX_B

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| CMPTP | 57 | 205 | `D0,D1,4→K4M0` | `CAL_API_MATRIX_B.MPU#NET1` |
| DCMPT | 58 | 205 | `D0,D1,4→K8M0` | `...#NET2` |
| DCMPTP | 59 | 205 | همان (P) | `...#NET3` |
| MVM | 196 | 168 | `K4M0,K4M10→K4M20` | `...#NET4` |
| MVMP | 197 | 168 | همان (P) | `...#NET5` |
| DMVM | 198 | 168 | `K8M0,K8M10→K8M20` | `...#NET6` |
| DMVMP | 199 | 168 | همان (P) | `...#NET7` |

فقط دستورهایی انتخاب شدند که output آن‌ها آخر operand order است.
`MAND/MOR/MXOR/MXNR/MINV/MBS/MBR` کنار گذاشته شدند چون ترتیب آن‌ها
`S1,S2,D,n` یا `S,D,n` است و encoder فعلی group1 را قبل از group2
می‌نویسد. برای خروجی ۳۲بیتی `DCMPT/DCMPTP` از `K8M0` استفاده شد تا
warning `kn-partial-width` نباشد.

## 2026-12-07 — پردازش داده/چک‌سام/حافظه Program-only (۱۵ دستور)

۱۵ دستور Program-only در دو بستهٔ MPU روی **DVP-ES2** ایمپورت و کامپایل شد.
فایل‌ها: `calibration/CAL_API_DATA_A.*` (۸ شبکه) و
`calibration/CAL_API_DATA_B.*` (۷ شبکه).

### CAL_API_DATA_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| WSUM | 500 | 179 | `D0,4→D10` | `CAL_API_DATA_A.MPU#NET1` |
| WSUMP | 501 | 179 | همان (P) | `...#NET2` |
| DWSUM | 502 | 179 | `D0,4→D10` | `...#NET3` |
| DWSUMP | 503 | 179 | همان (P) | `...#NET4` |
| LRC | 277 | 107 | `D0,4→D10` | `...#NET5` |
| LRCP | 278 | 107 | همان (P) | `...#NET6` |
| CRC | 279 | 108 | `D0,4→D10` | `...#NET7` |
| CRCP | 280 | 108 | همان (P) | `...#NET8` |

### CAL_API_DATA_B

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| GPS | 405 | 177 | `D0→D10` | `CAL_API_DATA_B.MPU#NET1` |
| DSPA | 406 | 178 | `D0→D10` | `...#NET2` |
| CSFO | 422 | 207 | `X0,D0→D10` | `...#NET3` |
| COPRW | 499 | 342 | `1,2,3,4,D0→M0` | `...#NET4` |
| ASDRW | 281 | 206 | `D0,1→D10` | `...#NET5` |
| MEMW | 374 | 149 | `D2000,10,4` | `...#NET6` |
| MEMWP | 375 | 149 | همان (P) | `...#NET7` |

محدودهٔ `S` در `MEMW/MEMWP` طبق CHM صفحهٔ 206 فقط `D2000~D9999` است.
کالیبراسیون با `D2000` انجام شد؛ این محدودیت باید در
`catalog/operand-constraints.json` ثبت و توسط gate اجرا شود، چون
`D0~D9999` در `device-ranges.json` فقط محدودهٔ کلی خانواده است.

## 2026-12-07 — I/O/bit/VFD بدون خروجی Program-only (۲۰ دستور)

۲۰ دستور Program-only در سه بستهٔ MPU روی **DVP-ES2** ایمپورت و کامپایل شد.
همهٔ آن‌ها بدون operand خروجی‌اند (`split=[n,0]`)، `fb_safe=false` و
`program_only=true`. فایل‌ها: `calibration/CAL_API_IO_A.*` (۶ شبکه)،
`calibration/CAL_API_VFD_A.*` (۵ شبکه) و `calibration/CAL_API_BIT_A.*`
(۹ شبکه).

### CAL_API_IO_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| REF | 160 | 50 | `X0,8` | `CAL_API_IO_A.MPU#NET1` |
| REFP | 161 | 50 | همان (P) | `...#NET2` |
| MTR | 164 | 52 | `X0,Y0,M0,2` | `...#NET3` |
| IST | 180 | 60 | `X0,S20,S60` | `...#NET4` |
| ANR | 149 | 47 | بدون operand | `...#NET5` |
| ANRP | 150 | 47 | بدون operand (P) | `...#NET6` |

`IST` اولین بار با `D1=S0/D2=S9` ساخته شد و ISPSoft رد کرد. طبق دفترچهٔ
برنامه‌نویسی ES2 صفحهٔ 3-159، محدودهٔ `D1`/`D2` فقط `S20~S911` و
`D1 < D2` است؛ `S0~S9` نقاط initial-state خود IST و `S10~S19` برای
zero-return رزرو شده‌اند. بسته با `S20/S60` بازسازی و سپس کامپایل شد.
محدودیت در `catalog/operand-constraints.json` ثبت شد و gate کد
`operand-range` (و برای ترتیب، `operand-order`) می‌دهد.

### CAL_API_VFD_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| FWD | 272 | 102 | `1,100,1` | `CAL_API_VFD_A.MPU#NET1` |
| REV | 273 | 103 | `1,100,1` | `...#NET2` |
| STOP | 274 | 104 | `1,100,1` | `...#NET3` |
| RDST | 275 | 105 | `1,0` | `...#NET4` |
| RSTEF | 276 | 106 | `1,1` | `...#NET5` |

### CAL_API_BIT_A

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| BOUT | 251 | 266 | `D0,1` | `CAL_API_BIT_A.MPU#NET1` |
| BSET | 253 | 267 | `D0,1` | `...#NET2` |
| BRST | 255 | 268 | `D0,1` | `...#NET3` |
| DBOUT | 252 | 266 | `D10,1` (32-bit) | `...#NET4` |
| DBSET | 254 | 267 | `D10,1` (32-bit) | `...#NET5` |
| DBRST | 256 | 268 | `D10,1` (32-bit) | `...#NET6` |
| DELAY | 362 | 143 | `100` | `...#NET7` |
| DELAYP | 363 | 143 | همان (P) | `...#NET8` |
| TWR | 440 | 167 | `D100` (۷ کلمه) | `...#NET9` |

`BOUT/BSET/BRST` انتخاب بیت `n=0~15` (نسخهٔ ۱۶بیتی) و
`DBOUT/DBSET/DBRST` انتخاب بیت `n=0~31` (نسخهٔ ۳۲بیتی) دارند؛ CHM صفحات
494~496. `DELAY/DELAYP` مقدار `S=1~1000` با واحد 0.1ms دارند (CHM 201).
F6 (۲۰۲۶-۱۲-۰۸): این rangeها اکنون با `kind: "constant"` در
`operand-constraints.json` ثبت شده‌اند و gate برای literal خارج از محدوده
`operand-value-range` می‌دهد. برای `FWD/REV/STOP` فقط `S1=0~255` (اجتماع
`M1177=OFF/ON`) enforce می‌شود؛ `S2` و `n` به مدل VFD/حالت وابسته‌اند و
مستند شده‌اند ولی hard-enforce نمی‌شوند. `RDST.n=0~3` و `RSTEF.n=1~2`
نیز ثبت شده‌اند.

## 2026-12-07 — positioning output-last Program-only (۵ دستور)

پنج دستور Program-only در یک بستهٔ MPU روی **DVP-ES2** ایمپورت و کامپایل شد.
همه single-output-last (`split=[n,1]`)، `fb_safe=false`،
`destination=local-bit` و `program_only=true`. فایل:
`calibration/CAL_API_POS_A.*` (۵ شبکه).

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DVSPO | 419 | 198 | `D100,1000,D102→Y0` | `CAL_API_POS_A.MPU#NET1` |
| DICF | 420 | 199 | `D100,D102→Y0` | `...#NET2` |
| DICFP | 421 | 199 | همان (P) | `...#NET3` |
| DCLLM | 485 | 197 | `X6,2000,D104→Y2` | `...#NET4` |
| DZRN | 412 | 156 | `1000,100,X1→Y2` | `...#NET5` |

قواعد:
- `DVSPO/DICF/DICFP/DCLLM` خروجی `D` فقط `Y0` یا `Y2` است (ES2 manual
  3-479/3-483/3-472 و CHM 480/487/481). این allowed-set در
  `operand-constraints.json` با فیلد `allowed` ثبت شد و gate کد
  `operand-range` می‌دهد.
- `DCLLM.S1` اگر `X` باشد فقط `X4` (برای `Y0`) یا `X6` (برای `Y2`) مجاز
  است (manual 3-472)؛ در فایل ثبت شد.
- `DVSPO.S3` دو دستگاه متوالی است؛ `DICF/DICFP.S1/S2/D` باید با
  `DVSPO.S1/S3/D` یکی باشد. این coupling فعلاً فقط مستند است.
- `DICFP` صفحهٔ CHM جدا ندارد؛ از صفحهٔ `DICF` (487) استفاده می‌کند و
  `help_status=missing` است.

## 2026-12-07 — multi-output positioning Program-only (۴ دستور)

چهار دستور Program-only با دو output در یک `TYPE=12` روی **DVP-ES2**
ایمپورت و کامپایل شدند. همه `fb_safe=false`، `banned_in_fb=true`،
`program_only=true` و `destination="multi-output"`. فایل:
`calibration/CAL_API_POS_B.*` (۴ شبکه).

| دستور | `API_NUM` | Delta API | شکل | شاهد |
|---|---:|---:|---|---|
| DDRVA | 418 | 159 | `20000,2000→Y0,Y1` | `CAL_API_POS_B.MPU#NET1` |
| DDRVI | 416 | 158 | `20000,2000→Y2,Y3` | `...#NET2` |
| DPLSV | 414 | 157 | `20000→Y0,Y1` | `...#NET3` |
| DABSR | 410 | 155 | `X0→Y4,D200` | `...#NET4` |

نکات:
- پیش از این batch، probe تک‌دستوری `CAL_API_MULTI_A` (`DDRVA`) ساخته و با
  موفقیت import/کمپایل شد؛ شکل دو-output (`TYPE=12` با دو `VAR_NAME`) تأیید
  شد. سیاست `destination="multi-output"` در gate هر output را از نظر خالی
  نبودن، constant نبودن و scalar بودن بررسی می‌کند.
- `DDRVA/DDRVI`: مپینگ پایه `D1=Y0/Y2` و `D2=Y1/Y3`؛ ES2/EX2 V3.46+
  مپینگ `D1=Y0..Y3` و `D2=Y4..Y7` را هم دارد. به‌خاطر وابستگی به firmware،
  این مپینگ‌ها به‌صورت allowed-set در `operand-constraints.json` ثبت نشدند
  و فقط مستند شده‌اند.
- `DPLSV`: `D1=Y0/Y2` و `D2=Y1/Y3`؛ به‌صورت allowed-set در
  `operand-constraints.json` ثبت شد (manual 3-405).
- `DABSR`: `S` سه دستگاه، `D1` سه دستگاه (MR-J2) یا دو دستگاه (ASDA-A2)،
  `D2` دو دستگاه (MR-J2) یا چهار دستگاه (ASDA-A2) را اشغال می‌کند؛ فقط
  ۳۲بیتی و یک‌بار در برنامه. CHM 212 و manual 3-394.

## 2026-12-07 — array/time/display/keypad Program-only (۱۴ دستور)

چهاردهمین دورهٔ array روی **DVP-ES2** در چهار بستهٔ MPU ایمپورت و کامپایل شد.
همه Program-only، `fb_safe=false` و `banned_in_fb=true` هستند.

| بسته | دستورها | `API_NUM` | شکل | شاهد |
|---|---|---|---|---|
| `CAL_API_ARRAY_C` | TWRP/TTMR/PR/SPD/GPWM | 441/188/210/168/364 | 1/0، 2/0، 1/1، 2/1، 2/1 | `CAL_API_ARRAY_C.MPU#NET1..5` |
| `CAL_API_ARRAY_D` | PID/DPID/DHSZ | 247/248/167 | 3/1 (هر سه) | `CAL_API_ARRAY_D.MPU#NET1..3` |
| `CAL_API_ARRAY_E` | TKY/DTKY/HKY/DHKY | 200/201/202/203 | 1/2، 1/2، 1/3، 1/3 | `CAL_API_ARRAY_E.MPU#NET1..4` |
| `CAL_API_ARRAY_F` | HOUR/DHOUR | 442/443 | 1/2 (هر دو) | `CAL_API_ARRAY_F.MPU#NET1..2` |

نکات:
- `HKY/DHKY` سه output دارند؛ بستهٔ `CAL_API_ARRAY_E` هم‌زمان probe
  سه‌output بود و با موفقیت کامپایل شد.
- `SEGL` در این دوره نبود؛ بعداً با `CAL_API_INTERLEAVED_B` کالیبره شد
  (بخش ۲۰۲۶-۱۲-۰۸ پایین‌تر).
- `SPD` از سیاست `array-5-word` استفاده می‌کند (پنج کلمهٔ خروجی). بقیهٔ
  occupancyها (PR 10 خروجی، PID 20 کلمه، DPID 21 کلمه، DHSZ 3 بیت،
  TKY 10 ورودی/10 بیت، HKY/DHKY 4 ورودی/4 خروجی/8 بیت، HOUR 2 کلمه،
  DHOUR 3 کلمه) فقط مستند شده‌اند؛ schema فعلی constraints برای آن‌ها
  کافی نیست.
- TTMR: n=0~2؛ بسته از n=1 استفاده می‌کند.

## 2026-12-08 — probe ترتیب operand (۲ دستور)

Tier-0 روی ۳۳۵ دستور verified نشان داد `.src` از ترتیب اعلان `.api`
(`inputs` سپس `outputs`) پیروی می‌کند، نه از `code_order` نمایشی؛ ۳۲ دستور
verified از قبل خروجی را وسط `code_order` داشتند (`BMOV`, `SMOV`, `SFTR`, ...).
برای تأیید، دو probe تک‌دستوری روی **DVP-ES2** ساخته و با موفقیت
import/کامپایل شد.

| بسته | دستور | `API_NUM` | Delta API | ترتیب نمایش | `.src` split | شاهد |
|---|---|---:|---:|---|---|---|
| `CAL_API_INTERLEAVED_A` | MINV | 458 | 184 | `S,D,n` | `[2,1]` (`S,n > D`) | `CAL_API_INTERLEAVED_A.MPU#NET1` |
| `CAL_API_INTERLEAVED_B` | SEGL | 207 | 74 | `S,D,n` | `[2,1]` (`S,n > D`) | `CAL_API_INTERLEAVED_B.MPU#NET1` |

نکات:
- هر دو `program_only`، `fb_safe=false` و `banned_in_fb=true` هستند.
- operandها: `MINV K4M0 K16 > K4Y0` و `SEGL D0 K1 > Y0`.
- `SEGL.S` در `.api` از نوع `ARRAY [2] OF WORD` است و `D` یک پایهٔ `Y`
  (۸ یا ۱۲ ترمینال) است؛ constraint اضافی لازم نبود.
- نتیجه: ۳۹ candidate باقی‌ماندهٔ همان خانواده دیگر به المان encoder جدید
  نیاز ندارند؛ فقط کالیبراسیون (Batch I1–I4) باقی است.

## 2026-12-08 — خانوادهٔ interleaved (۴۳ دستور، ۷ بسته)

۴۳ دستور supported در یک دور import روی **DVP-ES2** تأیید شدند (I1–I4 + دو
quick-win). همه Program-only، split `[inputs, outputs]`، و خروجی در
`code_order` وسط قرار می‌گیرد.

| بسته | دستورها (`API_NUM`) | تعداد | شاهد |
|---|---|---:|---|
| `CAL_API_INTERLEAVED_C` | MINVP 459, MBS 466, MBSP 467, MBR 468, MBRP 469, HEX 235, HEXP 236, CCD 237, CCDP 238, MEMR 370, MEMRP 371 | 11 | `CAL_API_INTERLEAVED_C.MPU#NET1..11` |
| `CAL_API_INTERLEAVED_D` | SER 181, SERP 182, DSER 183, DSERP 184, ABSD 185, DABSD 186, INCD 187, RAMP 192, DRAMP 194, DTM 407, DTMP 408 | 11 | `...#NET1..11` |
| `CAL_API_INTERLEAVED_E` | FROM 220, FROMP 221, DFROM 222, DFROMP 223, RS 228, MAND 450, MANDP 451, MOR 452, MORP 453, MXOR 454, MXORP 455, MXNR 456, MXNRP 457 | 13 | `...#NET1..13` |
| `CAL_API_INTERLEAVED_F` | SORT 193, DSORT 195 | 2 | `...#NET1..2` |
| `CAL_API_INTERLEAVED_G` | DSW 204, ARWS 208 | 2 | `...#NET1..2` |
| `CAL_API_INTERLEAVED_H` | DMOVR 342, DMOVRP 343 | 2 | `...#NET1..2` |
| `CAL_API_INTERLEAVED_I` | REFF 162, REFFP 163 | 2 | `...#NET1..2` |

نکات:
- `MEMR/MEMRP` نقش `D` باید `D2000~D9999` باشد (CHM 205)؛ در
  `operand-constraints.json` ثبت شد.
- `DMOVR/DMOVRP.S` در `.api` به‌اشتباه `R` است؛ ISPSoft یک literal اعشاری
  (REAL) می‌پذیرد و `R`/`F` را رد می‌کند (CHM 246). override در
  `Extract-IspsoftApi.mjs` ثبت شد.
- `DTM/DTMP`: `m=K0..K7` و `n=1~256` (CHM 486).
- `HEX/HEXP`: `n` تعداد بیت تبدیل‌شده (CHM 384)؛ `CCD/CCDP`: `n` تعداد
  بایت‌های جمع‌شده (CHM 385).
- `SER/SERP`: `n` تعداد رجیسترهای مقایسه (CHM 363)؛ `RAMP/DRAMP`: `n`
  تعداد scan و `D+1` شمارندهٔ scan (CHM 369).
- `SORT/DSORT`: خروجی `m1 × m2` رجیستر از `D` (CHM 370)؛
  `FROM/DFROM`: `m1` شمارهٔ ماژول و `m2` شمارهٔ CR (CHM 379).
- `DSW`: `n=1` یک DIP چهاررقمی؛ `ARWS`: `S` پایهٔ چهار کلید (CHM 373/376).
- `REFF/REFFP`: `n` زمان پاسخ فیلتر ورودی در `D1020/D1021` (CHM 353).

## 2026-12-08 — CANopen/ES2-C و `ASC` (۱۶ دستور)

۱۵ دستور CANopen و `ASC` روی **DVP-ES2** import و کامپایل شدند. ISPSoft 3.25
مدل جداگانه‌ای به نام ES2-C ندارد و این مجموعه روی ES2 کامپایل می‌شود؛ بنابراین
`ES2-C` به‌عنوان alias همان ES2 مدل شده است و مارکر `ES2-C` در CSV فقط
اطلاعاتی است.

| بسته | دستورها (`API_NUM`) | تعداد | شاهد |
|---|---|---:|---|
| `CAL_API_ES2C_A` | CANRS 497, COPWL 552, DCOPWL 553, RSTD 554, EMER 555, ZRNM 556 | 6 | `CAL_API_ES2C_A.MPU#NET1..6` |
| `CAL_API_ES2C_B` | INITC 487, ASDON 488, CASD 489, DDRVIC 491, DDRVAC 493, PLSVC 494, DPLSVC 495, ZRNC 496, DZRNC 551 | 9 | `CAL_API_ES2C_B.MPU#NET1..9` |
| `CAL_API_ASC_C` | ASC 209 | 1 | `CAL_API_ASC_C.MPU#NET1` |

نکات:
- `ASC.S` یک literal رشته‌ای ۸ کاراکتری است و در `.src` به شکل
  `VAR_NAME="ABCDEFGH"` نوشته می‌شود؛ `D` از نوع `T/C/D` است. فرم بدون
  کوتیشن رد شد.
- `instruction-families.csv` این ۱۵ دستور را در بخش ۳.۷ با `ES2-C` علامت
  می‌زند و در بخش ۳.۶ با `V`؛ چون روی ES2 کامپایل شدند، `ES2/EX2` معتبر
  می‌ماند.
- همه Program-only هستند (`fb_safe=false`, `banned_in_fb=true`).

## 2026-12-08 — CJ/CJP (۲ دستور)

CJ (SRC API 0، Delta API 0) و CJP (SRC API 1، Delta API 0) روی **DVP-ES2**
import و کامپایل شدند.

| بسته | دستور | .src split | شاهد |
|---|---|---|---|
| CAL_API_CJ_A | CJ | [1,0] | CAL_API_CJ_A.MPU#NET1 |
| CAL_API_CJ_B | CJP | [1,0] | CAL_API_CJ_B.MPU#NET1 |

نکات:
- برچسب pointer در فیلد شبکه است: NET_LABEL=P0: (با دو نقطه) و معمولاً
  NET_MODIFY=TRUE.
- زنجیره: TYPE=11 VAR_NAME=P0 + TYPE=9 SYMB=CJ API_NUM=0 +
  TYPE=12 خالی + TYPE=7.
- New-FbNetwork ... -Label 'P0' خودش دو نقطه را اضافه می‌کند.
- بدون label، شبکه همچنان NET_LABEL= خالی تولید می‌کند (سازگاری کامل).

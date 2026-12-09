# 20 — خانوادهٔ PLC و دستورهای مجاز (instruction-families.csv)

## منبع رسمی

فایل `catalog/instruction-families.csv` نسخهٔ استخراج‌شدهٔ جدول
«Numerical List of Instructions» دلتاست. منبع اولیه:
`<path>` و PDF مرجع
`<path>`.

این فایل تعیین می‌کند هر دستور در کدام خانوادهٔ PLC مجاز است. ستون‌های خانواده:

| ستون | خانواده |
|---|---|
| `ES2/EX2` | DVP-ES2 و DVP-EX2 |
| `SS2` | DVP-SS2 |
| `SA2` | DVP-SA2 |
| `SE` | DVP-SE |
| `SX2` | DVP-SX2 |

مقدار `V` یعنی دستور در آن خانواده مجاز است. `ES2-C` یک نسخهٔ جداگانه است و
معادل `V` برای ES2/EX2 نیست. ستون `PULSE` جدول منبع قابل‌اعتماد نیست (مثلاً
برای `CJ` مقدار `V` گرفته)؛ برای P-variantها از خود نام دستور استفاده کنید.

## قواعد پارس

- ردیف‌ها ممکن است تکراری باشند (نسخهٔ عادی و `ES2-C`). خانواده‌ها با OR
  ادغام می‌شوند.
- هر ردیف می‌تواند `Mnemonic_16bit` و `Mnemonic_32bit` داشته باشد؛ هر دو
  به‌عنوان کلید ثبت می‌شوند.
- برای P-variantها اگر کلید دقیق پیدا نشد، پسوند `P` حذف و کلید پایه جستجو
  می‌شود. دستورهایی که واقعاً با `P` تمام می‌شوند (`CMP`, `ZCP`) کلید دقیق
  دارند و اول match می‌شوند.
- خانواده‌های قدیمی (`ES/EX/SS`, `SA/SX/SC`, `EH2/SV`, `EH3/SV2`) در این
  CSV نیستند؛ برای آن‌ها نتیجه `unknown` است و gate فقط هشدار می‌دهد.

## مصرف‌کننده‌ها

- **Toolkit:** فایل منبع در `catalog/instruction-families.csv` نگهداری
  می‌شود و با `sync:toolkit` به extension و MCP کپی می‌شود.
- **Extension gate:** `src/toolkit/instructionFamilies.ts` فایل را می‌خواند.
  برای target شناخته‌شده (ES2/EX2، SS2، SA2، SE، SX2) اگر دستور در ستون
  خانواده `V` نداشته باشد، violation با کد `instruction-family-unsupported`
  صادر می‌شود. `partial` (گروه `SA2/SX2`) نیز violation است. اگر ردیفی برای
  دستور نباشد، فقط warning `family-unrecorded` است.
- **`read_catalog` و system prompt:** ایندکس شامل `target_cpu`,
  `family_columns`, `family_blocked` و `family_unrecorded` است. مدل باید
  دستورهای `family_blocked` را برای target فعلی استفاده نکند.
- **MCP:** `health` خلاصهٔ خانواده و تعداد blocked را برمی‌گرداند؛ ابزار
  `catalog` همان `read_catalog` مشترک را با فیلدهای خانواده برمی‌گرداند.
- **Candidate report:** `Generate-IspsoftApiCandidates.mjs` برای هر candidate
  فیلد `family_supported` و خلاصهٔ `family_summary` را اضافه می‌کند.

## نتایج شناخته‌شده

- `DI/WDT/WDTP/FOR/NEXT`, `DCNT`, `ANS`, `STMR`: در همهٔ ستون‌ها `V`.
- `XCMP` (315) و `YOUT` (316): `SA2`, `SE`, `SX2` (و در ردیف الفبایی `ES2-C`)؛ برای ES2 خالص مجاز نیستند.
- `DMVRW`: فقط `SS2`.
- `FTC`: در ستون `ES2/EX2` مقدار `V3.22` دارد (نشانهٔ firmware)؛ parser فعلی فقط `V` دقیق را می‌پذیرد.
- `MINV` (184) و `SEGL` (74): در `ES2/EX2` مقدار `V`؛ با probe `CAL_API_INTERLEAVED_A/B` کالیبره شدند.
- ۴۳ دستور خانوادهٔ interleaved (۲۶ base + ۱۷ P) با `CAL_API_INTERLEAVED_C…I` verified شدند؛ همه در `ES2/EX2` مقدار `V` دارند.
- ۱۵ دستور CANopen و `ASC` با `CAL_API_ES2C_A/B` و `CAL_API_ASC_C` verified شدند. در ۲۰۲۶-۱۲-۰۸ همه روی **DVP-ES2** کامپایل شدند؛ `ES2-C` در ISPSoft مدل جدا ندارد و alias همان ES2 است.
- `CJ`/`CJP` با `CAL_API_CJ_A/B` verified شدند؛ برچسب pointer در `NET_LABEL=Pn:` (با دو نقطه) ذخیره می‌شود.
- برای ۴۱ candidate فعلی ES2: ۹ supported، ۴ unsupported، ۲۸ بدون ردیف.
- F5 (۲۰۲۶-۱۲-۰۸): برای ۶ P-variant درجای `INCP/DINCP/DECP/DDECP/NEGP/DNEGP`،
  split کاتالوگ از `.src` کالیبره (`[1,0]`) پیروی می‌کند؛ `.api` وندور `0/1`
  است و کاتالوگ API مشتق `group_override` مستند دارد. verified=۳۹۸ و
  candidates=۴۱ بدون تغییر.
- F6 (۲۰۲۶-۱۲-۰۸): rangeهای constant برای
  `BOUT/BSET/BRST/DBOUT/DBSET/DBRST/DELAY/DELAYP/FWD/REV/STOP/RDST/RSTEF`
  با `kind: "constant"` ثبت شد؛ gate کد `operand-value-range` می‌دهد.
  `S2`/`n` در FWD/REV/STOP به VFD/حالت وابسته‌اند و فقط مستند شده‌اند.

## به‌روزرسانی

CSV را از منبع Delta دوباره استخراج کنید و جای
`catalog/instruction-families.csv` بگذارید. سپس:

```powershell
cd <path>
npm run sync:toolkit
npm test
node scripts/Generate-IspsoftApiCandidates.mjs --toolkit <path>
```

تست `test/instructionFamilies.test.ts` صحت ستون‌ها، ادغام ردیف‌ها،
P-variantها و چند دستور شناخته‌شده (`XCMP`, `YOUT`, `DMVRW`, `FTC`) را
بررسی می‌کند.

## کارهای آینده (Phase 2)

Phase 1B در ۲۰۲۶-۱۲-۰۸ بسته شد: **۳۹۸ verified** و **۴۱ candidate** (۹
supported park‌شده، ۴ unsupported، ۲۸ unrecorded). موارد باقی‌مانده:

| # | مورد | تعداد | دلیل تعویق | شرط شروع |
|---|---|---:|---|---|
| F1 | DPU (ماژول حرکتی) | ۱۹ | operandهای `Module/Axis`؛ ماژول‌محور نه CPU | capability ماژول + manual |
| F2 | کتابخانه‌ای بدون ردیف family: `MC/MCR/STL/RET`, `ASCI/ASCIP`, `$MOV/$MOVP`, `PLSV` | ۹ | در `ES2.api` هست ولی ردیف family ندارد | استثنای سیاست + probe |
| F3 | `FTC` | ۱ | خانهٔ `V3.22`؛ parser فقط `V` را می‌پذیرد | parser نسخه‌دار + `min_firmware` + probe |
| F4 | `XCMP/YOUT` | ۲ | ۳.۶ منفی، ۳.۷ `ES2-C` | شاهد سخت‌افزاری ES2-C |
| F5 | متادیتای split در ۶ in-place P-variant | ۶ | **بسته شد ۲۰۲۶-۱۲-۰۸** — کاتالوگ از `.src` کالیبره `[1,0]` پیروی می‌کند؛ `group_override` مستند در extractor/validator | — |
| F6 | schema برای rangeهای constant | — | **بسته شد ۲۰۲۶-۱۲-۰۸** — `kind:"constant"` برای BOUT/BSET/BRST/D*/DELAY/FWD/REV/STOP.S1/RDST/RSTEF؛ `S2` و `n` در FWD/REV/STOP فقط مستند | — |
| F7 | منبع ۲۸ unrecorded | ۲۸ | 3.25 هم ردیف جدید ندارد | منبع Delta جدید |

شواهد: `pilot/source-hunt-2026-12-08.md`.

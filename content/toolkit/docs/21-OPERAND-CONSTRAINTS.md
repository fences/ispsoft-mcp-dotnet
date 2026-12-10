# 21 — محدودهٔ عددی operand (operand-constraints.json)

## چرا این فایل لازم است

جدول `.api` فقط **کلاس دستگاه** را می‌دهد (مثلاً `D`)، ولی بعضی دستورها
زیرمحدودهٔ عددی دارند. مثال واقعی:

- `MEMW` / `MEMWP`: ورودی `S` فقط `D2000~D9999` است (CHM صفحهٔ 206).
- `D0` از نظر کلاس `D` مجاز است، ولی ISPSoft آن را برای `MEMW` رد می‌کند.

`device-ranges.json` فقط محدودهٔ کلی خانواده را دارد (`D0~D9999`) و
`documented-instructions.json` هم برای `MEMW.S` فقط `device_range: "D"` ثبت
کرده است. بنابراین یک منبع جداگانه لازم است.

## قالب

`catalog/operand-constraints.json`:

```json
{
  "source": "ISP_Instruction_ENG.chm + DVP-ES2/EX2/SS2/SA2/SX2/SE programming manual (2018)",
  "source_version": "3.20",
  "constraints": {
    "MEMW": [
      {
        "role": "S",
        "device": "D",
        "min": 2000,
        "max": 9999,
        "source": "206.html",
        "note": "MEMW source must be in D2000~D9999"
      }
    ],
    "IST": [
      {
        "role": "D1",
        "device": "S",
        "min": 20,
        "max": 911,
        "source": "ES2 programming manual 3-159 (API 60); ISP_Instruction_ENG.chm#476.html",
        "note": "IST auto-mode step points are S20~S911 and D1 < D2"
      }
    ],
    "DVSPO": [
      {
        "role": "D",
        "device": "Y",
        "allowed": [0, 2],
        "source": "ES2 manual 3-479; ISP_Instruction_ENG.chm#480.html",
        "note": "DVSPO pulse output D supports only Y0 and Y2"
      }
    ]
  }
}
```

- کلیدها نام دستور (base و P جداگانه) هستند.
- `role` همان نقش operand در `.api` است (`S`, `S1`, `D`, ...).
- `device` حرف دستگاه مستقیم است (`D`, `T`, `C`, ...).
- `min`/`max` شمارهٔ دستگاه مستقیم هستند (برای rangeهای پیوسته).
- `allowed` مجموعهٔ شماره‌های مجاز است (برای rangeهای ناپیوسته مثل
  `Y0`/`Y2`). هر entry باید `min`/`max` یا `allowed` داشته باشد.
- `kind` اختیاری است؛ پیش‌فرض `device`. برای مقدار constant از
  `kind: "constant"` استفاده کنید و `device` را حذف کنید. در این حالت
  `min`/`max`/`allowed` روی **مقدار عددی literal** (مثلاً `16` در `.src`)
  اعمال می‌شود، نه شمارهٔ دستگاه:
  ```json
  "BOUT": [
    { "role": "n", "kind": "constant", "min": 0, "max": 15, "source": "CHM 494", "note": "..." }
  ],
  "RSTEF": [
    { "role": "n", "kind": "constant", "allowed": [1, 2], "source": "CHM 394", "note": "..." }
  ]
  ```
- برای P-variant اگر کلید دقیق نبود، از کلید base استفاده می‌شود.
- محدودیت‌های `device` فقط برای **Program** و operandهای دستگاه مستقیم
  اعمال می‌شوند؛ متغیر محلی FB (symbolic) مشمول آن نیست. محدودیت‌های
  `constant` روی literalهای عددی اعمال می‌شوند (فعلاً همهٔ دستورهای F6
  Program-only هستند).

## مصرف‌کننده‌ها

- **Gate:** `src/Ispsoft.Core/Catalog/OperandConstraints.cs` +
  `src/Ispsoft.Core/Gate/GateOperandChecks.cs`. اگر operand مستقیم خارج از
  `min..max` یا خارج از `allowed` باشد، violation با کد `operand-range`
  صادر می‌شود. برای literal خارج از range constant، کد
  `operand-value-range` صادر می‌شود. پیام شامل منبع CHM/manual است.
- **`catalog`:** برای هر دستور، `operand_constraints` در detail و فهرست
  `constrained_instructions` در ایندکس برمی‌گردد. مدل باید قبل از استفاده،
  محدوده را رعایت کند.
- **`health`:** تعداد constraintها را نشان می‌دهد.
- **docs/04:** هر batch که constraint دارد، در بخش خودش ذکر می‌شود.

**سیاست بازه‌های مدل‌محور:** این فایل برای همهٔ CPUها اعمال می‌شود و فیلتر
target ندارد. مقادیر فعلی از خانوادهٔ **ES2/EX2/SS2/SA2/SX2/SE** (دفترچهٔ 2018)
گرفته شده‌اند؛ مثلاً preset تایمر/شمارنده `D0~D9999` و فرکانس پالس `100,000`.
اگر روی مدلی با بازهٔ بزرگ‌تر (مثل EH3/SV2) gate مقداری را رد کرد که در آن مدل
مجاز است، ورودی را **با شاهد دفترچه** بازتر کنید و همان مورد را در تست ثبت
کنید؛ مقدار را بدون سند تغییر ندهید.

## افزودن constraint جدید

1. صفحهٔ CHM/manual مربوطه را بخوانید و `role` و (برای device) `device` یا
   (برای constant) `min`/`max`/`allowed` را استخراج کنید.
2. entry را در `constraints` اضافه کنید، `kind` را در صورت نیاز تنظیم کنید و
   `source` را دقیق ثبت کنید.
3. تست `tests/Ispsoft.Tests/OperandConstraintTests.cs` را برای یک مورد داخل و
   یک مورد خارج از محدوده اضافه کنید (device و constant جداگانه).
4. `dotnet build -c Release` و `dotnet test -c Release` را اجرا کنید.

## وضعیت فعلی

- `MEMW` و `MEMWP`: `S: D2000..D9999` (CHM 206).
- `IST`: `D1`/`D2` دستگاه `S` در `S20..S911` (دفترچهٔ ES2 صفحهٔ 3-159 و
  CHM 476). `S0~S9` نقاط initial-state خود IST و `S10~S19` برای
  zero-return رزرو شده‌اند؛ `S0`/`S9` باعث خطای کامپایل ISPSoft شدند.
  gate علاوه بر `operand-range`، برای `D1 >= D2` کد `operand-order` می‌دهد.
- `DVSPO`/`DICF`/`DICFP`/`DCLLM`: خروجی `D` فقط `Y0`/`Y2`
  (`allowed: [0,2]`) — ES2 manual 3-479/3-483/3-472 و CHM 480/487/481.
- `DCLLM`: ورودی `S1` اگر `X` باشد فقط `X4`/`X6` (`allowed: [4,6]`) —
  manual 3-472.
- `DPLSV`: `D1` فقط `Y0`/`Y2` و `D2` فقط `Y1`/`Y3` (`allowed`) — manual
  3-405.
- `DDRVA`/`DDRVI`: مپینگ پایه `D1=Y0/Y2` و `D2=Y1/Y3` است، ولی ES2/EX2
  V3.46+ مپینگ `D1=Y0..Y3` و `D2=Y4..Y7` را هم مجاز می‌کند. چون به firmware
  وابسته است، allowed-set ثبت نشد و فقط مستند شده است.
- `DABSR`: `S` سه دستگاه، `D1` دو/سه دستگاه و `D2` دو/چهار دستگاه را اشغال
  می‌کند؛ این occupancy در schema فعلی قابل بیان نیست و فقط مستند است.
- array batch (`TWRP/TTMR/PR/SPD/GPWM/PID/DPID/DHSZ/TKY/DTKY/HKY/DHKY/HOUR/DHOUR`):
  occupancyهای چنددستگاهی (مثلاً PR 10 خروجی، SPD 5 کلمه، PID 20 کلمه،
  DPID 21 کلمه، HKY/DHKY 4+4+8) فقط مستند شده‌اند. `SPD` از
  `array-5-word` استفاده می‌کند. `SEGL` با probe `CAL_API_INTERLEAVED_B`
  کالیبره شد و split آن `S,n > D` است؛ constraint اضافی ندارد.
- `MEMR`/`MEMRP`: نقش `D` فقط `D2000~D9999` را می‌پذیرد (CHM 205؛ import
  2026-12-08). در `operand-constraints.json` ثبت شده و gate با
  `operand-range` رد می‌کند.
- `ASC.S` یک literal رشته‌ای **۸ کاراکتری** است که در `.src` به شکل
  `"ABCDEFGH"` نوشته می‌شود (CHM 377 + import 2026-12-08)؛ `.api` برای S
  هیچ دستگاهی ندارد. gate طول را با `api-operand-string-length` بررسی
  می‌کند و override آن در extractor ثبت شده است.
- استثنای غیرعددی: `DMOVR/DMOVRP.S` در `.api` به‌اشتباه `R` اعلام شده؛
  ISPSoft فقط یک literal اعشاری (REAL) را می‌پذیرد. این مورد در
  `Extract-IspsoftApi.mjs` به‌صورت override مستند اصلاح شده است.
- F5 (۲۰۲۶-۱۲-۰۸): `INCP/DINCP/DECP/DDECP/NEGP/DNEGP` در `.src` کالیبره operand
  `D` را در group1 دارند؛ کاتالوگ `split=[1,0]`، `group1=[D]`، `group2=[]` و
  `destination: in-place` را ثبت می‌کند و کاتالوگ API مشتق `group_override`
  مستند دارد. constraint عددی جدیدی اضافه نشد.
- F6 (۲۰۲۶-۱۲-۰۸) — constant-value ranges:
  - `BOUT/BSET/BRST`: `n = 0~15`؛ `DBOUT/DBSET/DBRST`: `n = 0~31`
    (CHM 494–496؛ ES2 manual 3-296).
  - `DELAY/DELAYP`: `S = 1~1000` با واحد 0.1ms (یا 5us با `M1148=ON`) —
    CHM 201؛ ES2 manual 3-350.
  - `FWD/REV/STOP`: `S1 = 0~255` (اجتماع `K0~K31` برای `M1177=OFF` و
    `K0~K255` برای `M1177=ON`) — ES2 manual 3-295~3-297. `S2` (فرکانس VFD)
    به مدل VFD وابسته است و `n` mode-dependent است؛ این دو **مستند شده‌اند
    ولی hard-enforce نمی‌شوند** تا false-positive برای VFDهای دیگر ایجاد نشود.
  - `RDST`: `n ∈ {0,1,2,3}` (CHM 393؛ ES2 manual 3-301).
  - `RSTEF`: `n ∈ {1,2}` (CHM 394؛ ES2 manual 3-305).
  - gate برای literal خارج از این محدوده‌ها `operand-value-range` می‌دهد؛
    محدودیت‌های device همچنان `operand-range` هستند.
- **F7 (۲۰۲۶-۱۲-۱۰):** پوشش از ۲۳ به **۷۳ دستور** گسترش یافت (نسخهٔ
  «proposed» با بازبینی Chapter 3 دفترچهٔ 2018). گروه‌های اضافه‌شده:
  پالس/موقعیت (`PLSY/DPLSY/PLSR/DPLSR/PWM/SPD/DZRN/DDRVI/DDRVA`)،
  شمارندهٔ سرعت‌بالا (`DHSCS/DHSCR/DHSZ`)، ارتباطی (`FROM/DFROM/TO/DTO/
  MODRD/MODWR/MODRW`)، جابه‌جایی/شیفت (`BMOV/FMOV/DFMOV/SFTR/SFTL/WSFR/
  WSFL/SFWR/SFRD/DECO/ENCO/MEAN/DMEAN`)، چرخش (`ROR/ROL/RCR/RCL/DROR/
  DROL/DRCR/DRCL`)، حلقه/تایمر (`TMR/CNT/FOR/TTMR/STMR/DTM/HEX/HEXP/MTR`)
  و `ANS`.
  - مقادیر مدل‌محور همان ارقام مستندشدهٔ خانوادهٔ ES2 هستند (مثلاً
    `TMR/CNT` preset تا `D9999` و فرکانس پالس تا `100000`). برای مدل‌های
    بزرگ‌تر، فقط با شاهد دفترچه و به‌همراه تست بازتر کنید.
  - فیلد `operand_notes` قواعد بین‌عملوندی (مثل `S1<=S2` یا `n2<=n1`) را
    **مستند** می‌کند؛ gate آن‌ها را اجرا نمی‌کند و `review` هم فقط متادیتاست.
  - تست `OperandConstraintTests` بارگذاری ۷۳ ورودی و چند مرز (device و
    constant) را تضمین می‌کند.
- بقیهٔ دستورها تا زمانی که CHM/دفترچه استخراج نشود، بدون constraint هستند.

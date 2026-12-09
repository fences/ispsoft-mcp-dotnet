# ۰۵ — راهنمای ساخت Function Block

مسیر استاندارد: **مشخصات md → تعریف PowerShell → بستهٔ `.FBU` → اعتبارسنجی رگرسیون → ایمپورت در ISPSoft**.

## ۰. پیش‌نیاز

- `docs/02-source-format.md` و `docs/03-ladder-model.md` را خوانده باشی.
- عنصرهای موردنیاز در `catalog/ispsoft-3.22.json` با وضعیت `verified` باشند.
- اگر عنصری نبود → `docs/06-unknown-element-protocol.md` (توقف و پرسش از کاربر).

## ۱. استخراج مشخصات

از فایل md این‌ها را بردار:

- نام FB (مثلاً `FB_JACK`) و زبان (`Ladder`).
- جدول متغیرها: Input / Output / Local با نوع و مقدار اولیه.
- شبکه‌های ASCII به‌ترتیب شماره.
- یادداشت ترتیب اجرا (کدام شبکه‌ها باید قبل/بعد باشند).

## ۲. ترجمهٔ هر شبکه به IR

| نردبان | تابع |
|---|---|
| `[ X ]` | `LdNo 'X'` |
| `[/ X ]` | `LdNc 'X'` |
| `( X )` | `LdOut 'X'` |
| `(S X)` | `LdSet 'X'` |
| `(R X)` | `LdRst 'X'` |
| `[ = A B ]` | `LdCmp '=' 'A' 'B'` |
| `[MOV a b]` | `LdMov 'a' 'b'` |
| `[ADD a b c]` | `LdAdd 'a' 'b' 'c'` |
| `[SUB a b c]` | `LdSub 'a' 'b' 'c'` |
| `[MUL a b c]` | `LdMul 'a' 'b' 'c'` |
| `[DIV a b c]` | `LdDiv 'a' 'b' 'c'` |
| `[INC a]` | `LdInc 'a'` |
| `[DEC a]` | `LdDec 'a'` |
| `[BMOV a n d]` | `LdBmov 'a' 'n' 'd'` (گروه۱ = `S,n`، گروه۲ = `D`) |
| `[XCH a b]` | `LdXch 'a' 'b'` |
| `[TMR T1 K10]` | `LdTmr 'T1' '10'` |
| `[CNT C1 K5]` | `LdCnt 'C1' '5'` |
| شاخهٔ موازی | `LdOr @( LdLeg @( ... ) ; LdLeg @( ... ) )` |
| دستور دیگر | `LdInst 'SYMB' <API_NUM> @(ورودی‌ها) @(خروجی‌ها)` — فقط اگر در کاتالوگ verified باشد |

هر شبکه = `New-FbNetwork '<عنوان>' @(عناصر سری) @(خروجی)`.

**قاعدهٔ طلایی:** فقط یک عنصر پایانی (کویل یا زنجیرهٔ دستور) در آرگومان سوم؛ بقیه در آرگومان دوم.

## ۳. قالب تعریف

فایل جدید در `fbs/<NAME>.ps1`:

```powershell
$Fb = @{
    Name   = 'FB_EXAMPLE'
    Folder = 'FB'

    Variables = @(
        New-FbVar 'IN'   'BOOL' 'VAR_INPUT'
        New-FbVar 'CLK'  'BOOL' 'VAR_INPUT'
        New-FbVar 'PT'   'WORD' 'VAR_INPUT'
        New-FbVar 'Q'    'BOOL' 'VAR_OUTPUT'
        New-FbVar 'PREV' 'BOOL' 'VAR'
        New-FbVar 'CNT'  'WORD' 'VAR'
    )

    Networks = @(
        New-FbNetwork 'Rising edge' @(
            LdNo 'CLK'
            LdNc 'PREV'
        ) @(
            LdOut 'Q'
        )

        New-FbNetwork 'Count' @(
            LdNo 'CLK'
            LdNc 'PREV'
            LdNo 'IN'
            LdCmp '<' 'CNT' 'PT'
        ) @(
            LdAdd 'CNT' '1' 'CNT'
        )

        New-FbNetwork 'Store previous clock' @(
            LdNo 'CLK'
        ) @(
            LdOut 'PREV'
        )
    )
}
```

نکته‌ها:

- عنوان شبکه‌ها **ASCII** باشد (فارسی را ISPSoft در کامنت رد می‌کند).
- `E` و `F` را به‌عنوان نام متغیر استفاده نکن.
- داخل FB هیچ آدرس سراسری (`X`, `Y`, `M`, `D`) به‌کار نبر؛ فقط متغیرهای خود FB.
- `TMR` و `CNT` داخل FB ممنوع است (طبق قرارداد پروژه)؛ برای زمان‌سنجی از ورودی `CLK` و شمارندهٔ نرم‌افزاری استفاده کن.

## ۴. ساخت و اعتبارسنجی

```powershell
# تست رگرسیون انکودر (باید PASS شود)
pwsh -NoProfile -File tools/Test-IspsoftPou.ps1

# ساخت بسته
pwsh -NoProfile -File tools/New-IspsoftFb.ps1 -Definition fbs/FB_JACK.ps1 -Verify
```

اگر مدل PLC پروژه عوض شده باشد، فیلد `0x10` هدر باید از همان پروژه بیاید؛ در این حالت یک بستهٔ همان پروژه را به `-Template` بده:

```powershell
pwsh -NoProfile -File tools/New-IspsoftFb.ps1 `
  -Definition fbs/FB_JACK.ps1 `
  -Template calibration/CAL_TMRCNT.FBU `
  -Verify
```

خروجی:

- `build/<NAME>.src.txt` — متن POU
- `build/<NAME>.FBU` — بستهٔ آمادهٔ ایمپورت
- `Verified : True` — یعنی بسته دوباره دیکود و بایت‌به‌بایت با متن مقایسه شد

## ۵. ایمپورت در ISPSoft

1. ISPSoft را باز کن و پروژهٔ مقصد را باز کن (فایل `.isp` قفل است وقتی باز است، پس قبل از هر کار ببند/باز کن).
2. کتابخانهٔ Function Block → Import → فایل `build/<NAME>.FBU`.
3. FB را باز کن و شبکه‌ها را چشمی با md مقایسه کن.
4. اگر خطا/هشدار نسخه داد → به `07-troubleshooting.md` برو.
5. در نهایت با PRG تست پروژه اجرا و رفتار را بسنج.

## ۶. چک‌لیست قبل از تحویل

- [ ] `tools/Test-IspsoftPou.ps1` = PASS
- [ ] `tools/Test-IspsoftInstructions.ps1` = PASS
- [ ] `New-IspsoftFb.ps1 ... -Verify` = Verified
- [ ] نام‌ها با جدول متغیرهای md یکی است (Input/Output/Local و نوع‌ها)
- [ ] تعداد شبکه‌ها با md می‌خواند (هر شکستن شبکه مستند شده باشد)
- [ ] هیچ شاخهٔ ناهمعرضی نمانده باشد (وگرنه بشکن)
- [ ] ترتیب شبکه‌ها همان ترتیب اجرای md است
- [ ] کاتالوگ برای عناصر جدید به‌روزرسانی شده است

## ۷. وقتی شبکه را می‌شکنی

اگر دو شاخه عرض متفاوت دارند و منطق اجازه می‌دهد، به‌جای تولید `T5` بیشتر، همان نتیجه را در دو شبکهٔ سری تکرار کن (مثل `FB_JACK` شبکهٔ ۰۲۵ → دو شبکهٔ `Up2 to Idle`). در کامنت تعریف و در گزارش تحویل دلیل را بنویس.

## 2026-10-28 — array and edge/inverter helpers

| عنصر | helper |
|---|---|
| `[↑ X ]` (LDP) | `LdLdp 'X'` |
| `[↓ X ]` (LDF) | `LdLdf 'X'` |
| `INV` | `LdInv` |
| `PLS D` | `LdPls 'D'` |
| `PLF D` | `LdPlf 'D'` |
| `ALT D` | `LdAlt 'D'` |
| `DDIV S1 S2 D` | `LdInst 'DDIV' 74 @('S1','S2') @('D')` |
| `CMP S1 S2 D` | `LdInst 'CMP' 20 @('S1','S2') @('D')` |
| `ZCP S1 S2 S D` | `LdInst 'ZCP' 24 @('S1','S2','S') @('D')` |

آرایه‌ها:

```powershell
New-FbVar 'Dw_Output' 'ARRAY [2] OF DWORD' 'VAR_OUTPUT' ''
New-FbVar 'W_Output'  'ARRAY [3] OF BOOL'  'VAR'        ''
```

`DDIV` با `ARRAY[2] OF DWORD` (خانهٔ ۰ quotient، خانهٔ ۱ remainder) و
`CMP`/`ZCP` با `ARRAY[3] OF BOOL` کالیبره شده‌اند. مقصد را با نام پایهٔ آرایه
بنویس (`Dw_Output`، نه `Dw_Output[0]`). `DIV16`/`DIV32` (API 115) فقط
quotient را ذخیره می‌کنند و به EH3/EH3L/SV2 v1.82+ محدودند.

## ۹. Program (`.MPU`)

Program از همان `New-FbVar`/`New-FbNetwork` استفاده می‌کند، با `Folder = 'PRG'`
و پسوند `.MPU`. تفاوت‌های اصلی:

- آدرس سراسری، `TMR`/`CNT`، `EI` و چند کویل موازی مجازند.
- فراخوانی FB: `LdCallFb 'FB_TYPE' 'INSTANCE' @(...) @(...)`؛ instance را با
  `New-FbVar 'INSTANCE' 'FB_TYPE' 'VAR' ''` اعلان کن.
- شاخهٔ چند کویل: `LdOutOr @( (LdOutLeg @((LdOut 'Y1'))), ... )`.
- ساخت: `tools/New-IspsoftProgram.ps1 -Definition prgs/<NAME>.ps1 -Verify`.

جزئیات کامل و نمونه‌های کالیبراسیون: `docs/08-program-format.md`.

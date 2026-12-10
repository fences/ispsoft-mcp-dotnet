# ۰۸ — ساخت Program (`.MPU`)

این سند مسیر جداگانهٔ ساخت Program را توضیح می‌دهد. قالب بسته با FB یکسان است
(هدر ۱۵۲ بایتی + ZIP + `Unzipped.src`)، ولی متادیتای POU و قواعد نردبان
متفاوت‌اند.

## ۱. تفاوت متادیتا

| فیلد | Function Block | Program |
|---|---|---|
| تگ پوشه | `<FBFolder>` | `<ProgramFolder>` |
| `ContentType` | `1` | `0` |
| `ContentName` | `NAME [FB,LD]` | `NAME [PRG,LD]` |
| `ContentPath` | `FB/NAME [FB,LD]` | `Program/NAME [PRG,LD]` |
| `P_type` | `1` | `0` |
| پسوند بسته | `.FBU` | `.MPU` |
| تعریف | `fbs/NAME.ps1` | `prgs/NAME.ps1` |

`P_Lang=1`، `P_En_Eno=TRUE` و `P_Priority=9999` در هر دو یکسان است.

## ۲. قواعد Program

- آدرس‌های سراسری `X/Y/M/D/T/C/S/SM/SD` مستقیماً مجازند و اعلان نمی‌شوند.
- `TMR` و `CNT` مجازند.
- شبکه می‌تواند ROOT خالی داشته باشد و فقط یک زنجیره در OUTLINK داشته باشد.
- چند کویل موازی در OUTLINK مجاز است؛ merge آن‌ها `TYPE=29` است.
- فراخوانی FB با `TYPE=8` انجام می‌شود:
  `TYPE=11` (پین‌های ورودی) + `TYPE=8` با `SYMB=<FB type>` و
  `DEV_NAME=<instance>` و `API_NUM=-1` + `TYPE=12` (پین‌های خروجی) + `TYPE=7`.
- این زنجیره همیشه در `ROOTLINK` قرار می‌گیرد؛ `OUTLINK` یا خالی می‌ماند یا فقط
  کویل ENO را نگه می‌دارد. قرار دادن `TYPE=8` در `OUTLINK` با کد
  `fb-call-in-outlink` رد می‌شود.
- هر instance باید در `LOCAL_VAR` با `New-FbVar <INSTANCE> <FB_TYPE> 'VAR' ''`
  اعلان شود.
- اگر Program فقط از FBهای همین بسته استفاده می‌کند، اول FBها را بساز و بعد
  Program را. تحویل نهایی: اول `.FBU`ها، بعد `.MPU`.
- `EI` (API 4) یک دستور Program-only است و در FB ممنوع است.

## ۳. نوشتن تعریف

```powershell
$Fb = @{
    Name   = 'MAIN_PROGRAM'
    Folder = 'PRG'
    Variables = @(
        New-FbVar 'MOTOR0' 'FB_MOTOR' 'VAR' ''
    )
    Networks = @(
        New-FbNetwork 'Call FB' @(
            LdNo 'M1000'
            LdCallFb 'FB_MOTOR' 'MOTOR0' @('X0', 'X1') @('Y0', 'M10')
        ) @()
        New-FbNetwork 'Timer' @((LdNo 'X2')) @((LdTmr 'T0' '50'))
        New-FbNetwork 'Two coils' @((LdNo 'M0')) @(
            LdOutOr @(
                (LdOutLeg @((LdOut 'Y1')))
                (LdOutLeg @((LdOut 'Y2')))
            )
        )
    )
}
```

ساخت:

```powershell
pwsh -NoProfile -File tools/New-IspsoftProgram.ps1 -Definition prgs/MAIN_PROGRAM.ps1 -Verify
```

`-Template` باید از همان خانوادهٔ PLC پروژهٔ مقصد باشد (فیلد `0x10`). پیش‌فرض
`calibration/SampleProgram.MPU` است.

## ۴. کالیبراسیون Program

برای هر عنصر جدید، مثل FB یک سه‌گانه اضافه کن:

```text
calibration/
├─ CAL_<TOPIC>.MPU       اکسپورت واقعی ISPSoft
├─ CAL_<TOPIC>.src.txt   خروجی Decode-IspsoftPackage.ps1
└─ CAL_<TOPIC>.ps1       تعریف متناظر
```

سپس:

```powershell
pwsh -NoProfile -File tools/Test-IspsoftPou.ps1 `
  -Definition calibration/CAL_<TOPIC>.ps1 `
  -Expected calibration/CAL_<TOPIC>.src.txt `
  -Kind PRG
```

و یک سطر به `tools/Test-Calibration.ps1` اضافه کن. تست فقط round-trip انکودر
را ثابت می‌کند؛ پذیرش نهایی import در ISPSoft است.

## ۵. نمونه‌های موجود

| فایل | پوشش |
|---|---|
| `CAL_PRG_IO.MPU` | I/O مستقیم، `TMR`، `CNT`، `MOV` |
| `CAL_PRG_FB_CALL.MPU` | یک FB call با پین‌ها و کویل ENO |
| `CAL_PRG_MULTI.MPU` | ۷ instance، فراخوانی بدون پین، `TYPE=29`، `EI`، ROOT خالی |

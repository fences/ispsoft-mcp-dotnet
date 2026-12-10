# ۰۲ — ساختار متن POU (`Unzipped.src`)

متن داخل بسته، یک DSL متنی است: تگ‌های `<...>` برای بلوک‌ها، `KEY=VALUE` برای فیلدها و `[LD_NODE] ... [END_LD_NODE]` برای عناصر نردبان. هیچ XML معتبری نیست؛ نباید با پارسر XML خوانده شود.

## اسکلت کلی

```text
<GroupPOUFolder>
<FBFolder>                                  # یا <ProgramFolder> برای PRG
<FolderContent>
ContentType=1                               # 1 = FB، 0 = PRG
ContentName=FB_JACK [FB,LD]
ContentPath=FB/FB_JACK [FB,LD]
</FolderContent>
</FBFolder>
</GroupPOUFolder>
<POU>
P_Name=FB_JACK
P_En_Eno=TRUE
P_Last_Chg=
P_type=1                                    # 1 = FB، 0 = PRG
P_Rtn_Type=
P_Lang=1                                    # 1 = Ladder
P_Step=0
P_Version=1.00
P_DeltaFB=FALSE
P_Security=
P_Active=TRUE
P_Priority=9999
P_DFBName=
(*
                                            # کامنت POU
*)
<LOCAL_VAR>
<VAR>
{ ... متغیرها ... }
</VAR>
</LOCAL_VAR>
<VAR_EXTERN>
</VAR_EXTERN>
<VAR_EXTERN_C>
</VAR_EXTERN_C>
<NETWORK_START>
...
</NETWORK_START>
...
</POU>
```

## اعلان متغیر

هر متغیر یک بلوک است:

```text
{
NAME : TYPE := INITIAL [@@] {SCOPE}
(*

*)
}
```

| بخش | مقدارهای مجاز |
|---|---|
| `NAME` | شناسه، حداکثر ۳۱ کاراکتر، بدون تکرار |
| `TYPE` | `BOOL`, `WORD`, `DWORD`, `TIMER`, `COUNTER`, … |
| `INITIAL` | `FALSE`/`TRUE`، عدد، یا **خالی** |
| `SCOPE` | `VAR_INPUT`, `VAR_OUTPUT`, `VAR` |

قواعد مشاهده‌شده در خروجی واقعی:

- `VAR_INPUT`: مقدار اولیه **خالی** است (`:=  [@@]`، دو فاصله).
- `VAR_OUTPUT` و `VAR`: `FALSE` برای بولی و `0` برای عددی.
- `[@@]` یعنی بدون آدرس؛ در FB هرگز آدرس سراسری نوشته نمی‌شود.
- ترتیب متغیرها همان ترتیب اعلان در ISPSoft است (ورودی‌ها، خروجی‌ها، لوکال).

## بلوک شبکه

```text
<NETWORK_START>
<PROPERTIES_START>
NET_ID=1
NET_LABEL=
NET_ACTIVE=TRUE
NET_BOOKMARK=FALSE
NET_MODIFY=FALSE
NET_FOLD=FALSE
(*
Reset Down1 counter
*)
<PROPERTIES_END>
<ROOTLINK_START>
... عناصر سری ...
<ROOTLINK_END>
<OUTLINK_START>
... خروجی شبکه ...
<OUTLINK_END>
<NETWORK_END>
```

- `NET_ID` از ۱ و به‌ترتیب.
- متن بین `(*` و `*)` کامنت شبکه است؛ **فقط ASCII** (ISPSoft کامنت فارسی را رد کرد).
- کامنت خالی یعنی `(*` سپس خط خالی سپس `*)`.

## ROOTLINK و OUTLINK

قاعدهٔ عملی (مطابق همهٔ نمونه‌ها):

- **آخرین عنصر** شبکه که خروجی است (کویل یا زنجیرهٔ دستور) در `OUTLINK` می‌رود.
- بقیهٔ عناصر (کنتاکت‌ها، مقایسه‌ها، شاخه‌ها) در `ROOTLINK`.
- شبکه‌ای که فقط دستور دارد (مثل `MOV STATE STATE_W`) `ROOTLINK` خالی دارد.
- **استثنا:** زنجیرهٔ فراخوانی FB (`TYPE=8`) عنصر سری است و همیشه در `ROOTLINK`
  می‌آید. `OUTLINK` در آن شبکه یا خالی است یا فقط کویل ENO دارد. زنجیرهٔ
  دستور پایانی (`TYPE=9` مثل `TMR`/`CNT`/`EI`) می‌تواند در `OUTLINK` باشد.

## عناصر نردبان

هر عنصر یک یا چند بلوک `[LD_NODE]` است. کدها و ترتیب دقیق در `03-ladder-model.md` آمده است.

نمونهٔ کنتاکت و کویل:

```text
[LD_NODE]
TYPE=1
DEV_NAME=CLK
[END_LD_NODE]
```

نمونهٔ زنجیرهٔ مقایسه (`STATE = 1`):

```text
[LD_NODE]
TYPE=11
<VAR_NODE_S>
VAR_NAME=STATE
VAR_NAME=1
<VAR_NODE_E>
[END_LD_NODE]
[LD_NODE]
TYPE=10
SYMB==
DEV_NAME=
API_NUM=-1
[END_LD_NODE]
[LD_NODE]
TYPE=12
[END_LD_NODE]
[LD_NODE]
TYPE=7
[END_LD_NODE]
```

## Program (PRG / MPU)

یک Program از همان قالب استفاده می‌کند، با این تفاوت‌ها:

```text
<ProgramFolder>
<FolderContent>
ContentType=0
ContentName=MainProgram [PRG,LD]
ContentPath=Program/MainProgram [PRG,LD]
</FolderContent>
</ProgramFolder>
...
P_type=0
...
<LOCAL_VAR>
</LOCAL_VAR>          # اگر متغیری نیست، بلوک <VAR> نوشته نمی‌شود
```

- مسیر همیشه `Program/<NAME>` است، نه `PRG/<NAME>`.
- متغیرهای Program معمولاً فقط instanceهای FB هستند؛ آدرس‌های سراسری (`X/Y/M/D/T/C`) مستقیماً در نودها استفاده می‌شوند و اعلان نمی‌شوند.
- `TMR`/`CNT`، `EI` و چند کویل موازی مجازند.
- فراخوانی FB:

```text
[TYPE=11 pins] [TYPE=8 SYMB=<FB type> DEV_NAME=<instance> API_NUM=-1] [TYPE=12 pins] [TYPE=7]
```

- شاخهٔ کویل موازی در `OUTLINK`: `[coil][coil][TYPE=29 LNK_C=2 LNK_L=1]`.
- شبکه می‌تواند ROOT خالی و فقط یک زنجیره در OUTLINK داشته باشد.
- نمونه‌های مرجع: `calibration/CAL_PRG_IO.MPU`، `CAL_PRG_FB_CALL.MPU`، `CAL_PRG_MULTI.MPU`.

## قواعد نگارشی سخت‌گیرانه

1. `CRLF` و بدون BOM؛ انکودینگ CP1252.
2. ترتیب فیلدها همانند نمونه‌ها؛ ISPSoft به آن حساس است.
3. خطوط خالی اضافی نگذار (به‌جز محل‌های مشخص‌شده در قالب بالا).
4. کامنت‌ها ASCII.
5. نام‌های `E` و `F` در این نسخه رزرو هستند؛ استفاده نکن.
6. پکیج فقط یک POU دارد. برای چند POU، ISPSoft معمولاً یک بسته به‌ازای هر POU می‌سازد.

## تولید خودکار

همهٔ این قالب در `tools/IspsoftPou.ps1` پیاده شده است؛ به‌جای دست‌نویس کردن متن، از `New-IspsoftSource` استفاده کن (بخش `05-authoring-guide.md`).

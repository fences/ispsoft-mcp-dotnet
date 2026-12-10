# 12 — راهنمای فارسی MCP (ISPSoft FB Studio)

این سند همهٔ قابلیت‌ها، ابزارها، پارامترها، تنظیمات و چرخهٔ کاری سرور MCP
`ispsoft` را به فارسی توضیح می‌دهد و با یک مثال فرضی کامل همراه است. مرجع
رفتاری و قرارداد دقیق، `docs/02-tool-contract.md`، `docs/03-config.md` و
`docs/04-definition-format.md` هستند؛ این سند برای استفادهٔ روزمره و آموزش است.

> نسخهٔ انگلیسی: [`docs/06-mcp-guide.md`](06-mcp-guide.md)

## فهرست

1. نگاه کلی
2. راه‌اندازی و تنظیمات
3. قرارداد نتیجه
4. ابزارهای read-only
5. ابزارهای چرخهٔ پلن (نوشتن)
6. چرخهٔ prepare → build → deliver
7. فرمت تعریف JSON
8. مثال فرضی کامل
9. خواندن و تحلیل پکیج موجود (`.FBU`/`.MPU`)
10. خطاهای رایج
11. امنیت و محدودیت‌ها
12. ارائهٔ تمیز در IDE
13. مراجع

---

## ۱) نگاه کلی

سرور `ispsoft` یک MCP server روی **stdio** است: ورودی/خروجی JSON-RPC 2.0،
`stdout` فقط پروتکل و `stderr` فقط لاگ. این سرور:

- تعریف POU را به‌صورت **JSON داده‌ای** می‌گیرد.
- `.src.txt` را بایت‌به‌بایت تولید می‌کند و آن را در `.FBU` (FB) یا `.MPU`
  (Program) بسته‌بندی و با round-trip تأیید می‌کند.
- پکیج موجود را رمزگشایی می‌کند.
- گیت کاتالوگ/قواعد را اجرا می‌کند.
- چرخهٔ پلن با `planId`/`planHash`، staging و تحویل دقیقاً دو فایل را حفظ می‌کند.
- هرگز اسکریپت، فرایند خارجی یا فراخوانی شبکه اجرا نمی‌کند.

۲۲ ابزار دارد: ۱۸ ابزار read-only و ۴ ابزار تغییردهنده. دادهٔ ثابت toolkit هم
به‌صورت منابع `ispsoft://` در دسترس است.

```mermaid
flowchart LR
    C["MCP client<br/>Kilo / VS Code / harness"] -->|stdio JSON-RPC| S["Ispsoft.Mcp"]
    S --> T1["ابزارهای read-only<br/>catalog, help, decode, ..."]
    S --> T2["چرخهٔ پلن<br/>prepare → build → deliver"]
    T1 --> K["Ispsoft.Core<br/>catalog / decoder / encoder / gate"]
    T2 --> K
```

---

## ۲) راه‌اندازی و تنظیمات

### اجرا

```text
Ispsoft.Mcp.exe                 # شروع سرور stdio (حالت عادی)
Ispsoft.Mcp.exe --version       # نام و نسخه
Ispsoft.Mcp.exe --print-config  # کانفیگ نهایی (بدون راز)
Ispsoft.Mcp.exe --doctor        # بررسی OS/‏.NET 4.8/مسیرها/کاتالوگ
Ispsoft.Mcp.exe --health        # گزارش JSON سلامت
Ispsoft.Mcp.exe approve <planId># ساخت فایل تأیید در حالت token
```

### اولویت تنظیمات

1. متغیرهای محیطی (`ISPSOFT_*`)
2. فایل کانفیگ JSON v1 (`--config` یا `ISPSOFT_CONFIG`)
3. مقادیر پیش‌فرض

مسیرهای نسبی در فایل کانفیگ نسبت به پوشهٔ همان فایل حل می‌شوند. کلیدهای ناشناس
نادیده گرفته می‌شوند.

### متغیرهای محیطی

| متغیر | معنا | پیش‌فرض |
|---|---|---|
| `ISPSOFT_CONFIG` | مسیر فایل کانفیگ JSON | — |
| `ISPSOFT_DATA_ROOT` | ریشهٔ دادهٔ کاربر | `%LOCALAPPDATA%\ispsoft-fb-mcp` |
| `ISPSOFT_TOOLKIT_ROOT` | کاتالوگ/docs/calibration | `<package>/content/toolkit` |
| `ISPSOFT_WORK_ROOT` | work store (`fbs`, `prgs`, `inbox`, plans, staging) | `<data>/work` |
| `ISPSOFT_OUTPUT_DIR` | پوشهٔ تحویل نهایی | `<data>/output` |
| `ISPSOFT_DECODED_DIR` | خروجی رمزگشایی | `<data>/decoded` |
| `ISPSOFT_STAGING_DIR` | ریشهٔ staging | `<work>/mcp-staging` |
| `ISPSOFT_PLANS_DIR` | رکورد پلن‌ها | `<work>/mcp-plans` |
| `ISPSOFT_APPROVALS_DIR` | فایل‌های تأیید | `<work>/mcp-approvals` |
| `ISPSOFT_CALIBRATION_ROOT` | overlay اختیاری کاتالوگ | — |
| `ISPSOFT_MODE` | `readonly` یا `write` | `readonly` |
| `ISPSOFT_APPROVAL_MODE` | `client`، `token` یا `none` | `client` |
| `ISPSOFT_TARGET_CPU` | مدل/گروه CPU یا `auto` | `auto` |
| `ISPSOFT_TARGET_FIRMWARE` | نسخهٔ firmware هدف | خالی |
| `ISPSOFT_DEFAULT_TEMPLATE` | قالب پیش‌فرض FB | `calibration/SampleFbGuide.FBU` |
| `ISPSOFT_PROGRAM_TEMPLATE` | قالب پیش‌فرض Program | `calibration/SampleProgram.MPU` |
| `ISPSOFT_REQUEST_TIMEOUT_MS` | timeout ابزار/ساخت | `240000` |
| `ISPSOFT_MAX_ATTACHMENT_KB` | حداکثر پیوست | `2000` |
| `ISPSOFT_MAX_DEFINITION_BYTES` | حداکثر اندازهٔ تعریف | `524288` |
| `ISPSOFT_PLAN_TTL_MS` | عمر پلن | `1800000` |
| `ISPSOFT_APPROVAL_TTL_MS` | عمر تأیید | `1800000` |
| `ISPSOFT_LOCK_TIMEOUT_MS` | انتظار قفل بین‌پروسه‌ای | `15000` |
| `ISPSOFT_ALLOW_OUTSIDE_READS` | اجازهٔ خواندن خارج از workspace (`1`/`true`) | `0` |
| `ISPSOFT_MCP_NAME` | نام سرور | `ispsoft-mcp` |
| `ISPSOFT_MCP_VERSION` | نسخهٔ سرور | نسخهٔ build |

> سرور هیچ تنظیماتی برای زمان‌اجرای اسکریپت خارجی ندارد.

### نمونهٔ کانفیگ کلاینت

```json
{
  "mcp": {
    "ispsoft": {
      "type": "local",
      "command": ["C:\\tools\\ispsoft-mcp\\Ispsoft.Mcp.exe"],
      "environment": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "%LOCALAPPDATA%\\ispsoft-fb-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "%USERPROFILE%\\ispsoft-fb-build",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_MODE": "readonly"
      },
      "timeout": 240000
    }
  }
}
```

برای نوشتن، `ISPSOFT_MODE=write` و یک `ISPSOFT_APPROVAL_MODE` غیر از `none`
لازم است (پیش‌فرض `client`).

---

## ۳) قرارداد نتیجه

هر ابزار یک `McpToolResult` برمی‌گرداند:

```json
{
  "content": [{ "type": "text", "text": "<JSON با تودرتوی 2 فاصله>" }],
  "structuredContent": { "...": "همان شیء" },
  "isError": false
}
```

- `text` همان payload به‌صورت JSON است.
- `structuredContent` همان شیء برای رندر/اعتبارسنجی کلاینت است.
- `_meta.chars` طول `text` است برای بودجه‌بندی context.
- خطاهای ابزار `isError: true` هستند، نه خطای پروتکل. هر خطا `code`، یکی از
  `message`/`summary`، و در صورت امکان `hint`/`next` دارد. stack trace هرگز
  برنمی‌گردد (فقط در stderr).

### فیلدهای افزوده (اختیاری)

| فیلد | معنا |
|---|---|
| `title` (در `tools/list`) | برچسب کوتاه انسانی هر ابزار برای UI و انتخاب ابزار |
| `hint` | راهنمای اصلاح خطا (مثلاً «targetCpu=DVP-ES2 بده») |
| `next` | فراخوانی بعدی در چرخهٔ پلن |
| `pointer` / `expected` / `allowed` / `suggestion` | جزئیات افزایشی خطاهای `validate_definition` / `prepare_plan` |
| `violations` / `warnings` / `errors` | آرایه‌های ساختاریافته در شکست `build_plan` (علاوه بر `detail`) |
| `truncated` / `nextOffset` | وضعیت صفحه‌بندی نتایج متنی بزرگ |

این فیلدها افزایشی‌اند و شکل `ok`/`code`/`summary`/`detail` را تغییر نمی‌دهند.

### راهنمای ارائه

`initialize.instructions` به مدل می‌گوید: به زبان کاربر پاسخ بده، شناسه‌ها
(`TYPE/SYMB/API_NUM` و آدرس دستگاه) را ترجمه نکن، خلاصه/جدول Markdown را به
JSON خام ترجیح بده، و برای سؤال دربارهٔ CPU از `health` + `device_range`
(و در صورت نیاز `catalog`) استفاده کند.

---

## ۴) ابزارهای read-only

| ابزار | پارامترها | کار |
|---|---|---|
| `health` | `detail?` | وضعیت سرور، mode/approval، target، templateها، کاتالوگ و runtime؛ `full` مسیرها و جزئیات مدل/toolkit را اضافه می‌کند |
| `catalog` | `instruction?`، `targetCpu?` | نمایهٔ کاتالوگ تأییدشده یا یک ورودی کامل؛ منبع حقیقت `TYPE/SYMB/API_NUM` |
| `search_catalog` | `query`، `status?`، `limit?`، `targetCpu?` | تطبیق فشردهٔ mnemonic (`name`، `source`، `api`، `status`، `family`) |
| `help` | `instruction`، `role?` | متادیتای CHM: نوع داده، محدوده، ثابت‌ها، صفحهٔ راهنما |
| `device_range` | `device`، `targetCpu?` | محدودهٔ X/Y/M/S/D/T/C، باند تایمر/شمارنده، بازهٔ `Kn` |
| `special_register` | `query`، `targetCpu?` | رجیستر ویژهٔ M/D با دامنه/زمان‌بندی و یادداشت CHM |
| `read_doc` | `name`، `section?`، `offset?`، `limit?` | مستندات toolkit، `22-definition-format.md` و `schema/pou-definition.schema.json`؛ فایل بزرگ اول فهرست می‌دهد |
| `search_docs` | `query`، `limit?` | جست‌وجوی خطی در مستندات با doc/section/line/snippet |
| `decode_package` | `path`، `includeText?` | رمزگشایی `.FBU/.MPU/.FCU/.CLU` + خلاصهٔ POU |
| `decode_isp` | `path`، `pou?`، `includeText?`، `offset?`، `limit?`، `pousOffset?`، `pousLimit?` | رمزگشایی پروژهٔ `.isp`/`.bak` محافظت‌نشده + فهرست صفحه‌بندی‌شدهٔ POU |
| `analyze_pou` | `path`، `pou`، `networkLimit?`، `variableLimit?` | خلاصهٔ ساختاری یک POU: متغیرها، شبکه‌ها، دستورالعمل‌ها، دستگاه‌ها |
| `list_definitions` | `limit?` | لیست `fbs/` و `prgs/` با نوع، تعداد، حجم و SHA-256 |
| `read_definition` | `name?`، `kind?`، `detail?`، `offset?`، `maxChars?` | خواندن `fbs|prgs/<NAME>.json` با provenance؛ `summary` متن را حذف می‌کند |
| `read_build_output` | `name`، `planId?` | خواندن `<NAME>.src.txt` از staging یا خروجی نهایی |
| `validate_definition` | `content`، `name?`، `kind?`، `targetCpu?`، `emitSource?`، `dryRun?` | اعتبارسنجی JSON (اسکیما/نام رزرو/preflight)؛ تولید اختیاری `.src` |
| `validate_source` | `srcText`، `name?`، `kind?`، `strictFbInterfaces?`، `targetCpu?`، `fbInterfaces?` | همان گیت کامل کاتالوگ/قواعد ساخت |
| `run_regression` | — | رگرسیون داخلی encoder + زنجیرهٔ دستورالعمل‌ها |
| `plan_status` | `planId?`، `limit?` | وضعیت یک پلن یا پلن‌های اخیر (پیش‌فرض ۵) |

### نکته‌های مهم

- `catalog` علاوه بر ورودی کامل، `family_columns`/`family_blocked`/
  `family_unrecorded` را برای CPU هدف نشان می‌دهد. دستورالعمل‌های
  `family_blocked` برای آن هدف معتبر نیستند.
- `help` فقط مستندات CHM است؛ وضعیت `verified` و `API_NUM` از `catalog`.
- `decode_package`:
  - `includeText=false` → خلاصه + اطلاعات بسته + خلاصهٔ POU.
  - `includeText=true` → متن `.src` (حداکثر ۲۰۰٬۰۰۰ کاراکتر) پس از
    `--- decoded text ---`.
  - مسیر می‌تواند مطلق، نسبی به `WorkRoot`، `file:///...`، داخل کوتیشن یا `~` باشد.
  - سقف ۶۴MB؛ فایل غیر-ZIP با کد `no-zip` رد می‌شود.
- `validate_source` همان گیت کامل `build_plan` را اجرا می‌کند (خانوادهٔ دستور،
  محدودهٔ operand، متادیتای API و scope رجیسترهای ویژه)؛ برای دیباگ بدون نوشتن
  پکیج مناسب است.
- `read_doc` علاوه بر مستندات toolkit، نام‌های `22`، `definition-format`،
  `schema/pou-definition.schema.json`، `pou-schema` و `schema` را می‌پذیرد.
- `list_definitions` آرایهٔ `definitions` را با `kind`، نام فایل، `pouName`،
  `declaredKind`، `bytes`، `sha256`، `parseOk` و تعداد متغیر/شبکه برمی‌گرداند.
- `validate_definition` با `emitSource=true` (یا `dryRun=true`) متن `.src`،
  تعداد بایت و SHA-256 را بدون نوشتن چیزی برمی‌گرداند.
- `health.docs` مجموعهٔ مستندات read_doc و فایل‌های گمشده را گزارش می‌کند و
  `health.definitionSchema` وضعیت اسکیمای بسته‌بندی‌شده را نشان می‌دهد.
- `decode_isp`:
  - پروژهٔ **محافظت‌نشده** را می‌خواند (هدر ۱۶۴ بایتی + DEFLATE خام)؛
  - هم لِی‌اوت ۳.۲۵ (جدول `0x94/0x98`) و هم لِی‌اوت قدیمی `0xA4/0xAA` را پشتیبانی می‌کند؛
  - `Active_CodePage` را تشخیص می‌دهد (مثلاً ۱۲۵۶) و متن را با همان کدپیج برمی‌گرداند؛
  - `pou=NAME` فقط یک POU را برمی‌گرداند؛ `includeText=true` کل متن پروژه را؛
  - `offset`/`limit` برای صفحه‌بندی متن بزرگ (پیش‌فرض ۲۰۰٬۰۰۰، حداکثر ۵۰۰٬۰۰۰)؛
  - `pousOffset`/`pousLimit` فهرست POU را صفحه‌بندی می‌کند و `pouTotal`/
    `pousTruncated`/`pousNextOffset` را گزارش می‌دهد؛
  - حجم بازشده با `ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES` (پیش‌فرض ۶۴MB) محدود است و
    پروژهٔ بزرگ‌تر با خطای `isp-too-large` رد می‌شود؛
  - سقف ۶۴MB فایل؛ هرگز فایل نمی‌نویسد.
- `analyze_pou` فقط ساختار (متغیرها، شبکه‌ها، دستورالعمل‌ها با `SYMB`/`API_NUM`،
  دستگاه‌ها) را برمی‌گرداند تا پروژهٔ بزرگ بدون متن خام قابل تحلیل باشد.
- نتایج متنی بزرگ `_meta.chars` و در صورت صفحه‌بندی `truncated`/`nextOffset`
  دارند؛ خطاهای ابزار هرگز stack trace ندارند (فقط به stderr می‌رود).
- `resources/list` و `resources/read` مستندات، اسکیما و جداول کاتالوگ را با URIهای
  مجاز `ispsoft://` ارائه می‌دهند.
- `run_regression` ممکن است چند دقیقه طول بکشد.

---

## ۵) ابزارهای چرخهٔ پلن (نوشتن)

| ابزار | پارامترها | خروجی |
|---|---|---|
| `prepare_plan` | `name`، `kind`، `content` (الزامی)؛ `targetCpu?`، `reason?`، `overwrite?`، `devicePlan?`، `fbInterfaces?` | `planId` + `planHash` |
| `build_plan` | `planId` (الزامی)؛ `expectHash?`، `template?` | ساخت staging + gate + هش‌ها |
| `deliver_plan` | `planId`، `approve` (الزامی و باید `true`)؛ `expectHash?`، `overwrite?` | کپی دقیقاً دو فایل به خروجی |
| `discard_plan` | `planId` | حذف رکورد و staging |

### قواعد کلیدی

- `prepare_plan` نیازمند `ISPSOFT_MODE=write` و `approvalMode != none` است.
- `targetCpu` باید **مدل دقیق** باشد؛ `auto` با کد `target-required` رد می‌شود و
  گروه بدون مدل با `target-ambiguous`.
- برای Program، `devicePlan` باید **همهٔ** آدرس‌ها/توکن‌های `Kn` را پوشش دهد.
- برای Program که FB صدا می‌زند، `fbInterfaces` هر FB لازم است.
- `build_plan` فقط داخل `.../mcp-staging/<planId>/` می‌نویسد.
- `deliver_plan` تنها ابزاری است که خروجی نهایی را می‌نویسد و دقیقاً
  `<NAME>.src.txt` + `<NAME>.FBU|.MPU` را کپی می‌کند.
- `planHash` = SHA-256 محتوای تعریف؛ `expectHash` باید همان باشد.
- پلن منقضی نمی‌تواند build/deliver شود.

---

## ۶) چرخهٔ prepare → build → deliver

```mermaid
sequenceDiagram
    participant U as کاربر/مدل
    participant M as MCP
    U->>M: prepare_plan(name, kind, content, targetCpu, devicePlan, fbInterfaces)
    M-->>U: planId + planHash + next
    U->>M: build_plan(planId, expectHash)
    M->>M: encode → pack → decode → compare
    M->>M: catalog gate
    M-->>U: staging + srcHash/packageHash + next
    U->>M: deliver_plan(planId, approve=true, expectHash)
    M-->>U: دو فایل نهایی + hashes
```

اگر ساخت شکست بخورد، پلن `failed` می‌شود و `hint`/`detail` علت را می‌گوید.
`discard_plan` فقط رکورد و staging را حذف می‌کند، نه تعریف `fbs/prgs` و نه خروجی
تحویل‌شده.

---

## ۷) فرمت تعریف JSON

سطح بالا:

```json
{
  "name": "MAIN",
  "kind": "prg",
  "comment": "",
  "enEno": true,
  "version": "1.00",
  "variables": [],
  "networks": []
}
```

- `name`: `^[A-Za-z_][A-Za-z0-9_]{0,30}$` و غیررزرو.
- `kind`: `fb` → `<NAME>.FBU`، `prg` → `<NAME>.MPU`.
- `enEno`/`version` اختیاری‌اند (پیش‌فرض `TRUE`/`1.00`).
- دست‌کم یک network لازم است.

متغیر:

```json
{ "name": "RUN", "type": "BOOL", "scope": "VAR_INPUT", "initial": "", "comment": "", "device": "" }
```

- `scope`: `VAR_INPUT`، `VAR_OUTPUT`، `VAR`، `VAR_IN_OUT`.
- `device` فقط برای `kind=prg` و `scope=VAR`.
- `comment` فقط ASCII.

انواع node:

| `kind` | نمونه | خروجی |
|---|---|---|
| `no` / `nc` / `ldp` / `ldf` | `{"kind":"no","device":"X0"}` | TYPE 1/2/3/4 |
| `inv` | `{"kind":"inv"}` | TYPE 26 |
| `out` / `set` / `rst` | `{"kind":"out","device":"Y0"}` | TYPE 13/15/16 |
| `cmp` | `{"kind":"cmp","operator":"=","a":"D0","b":"K10"}` | زنجیرهٔ ۱۱+۱۰+۱۲+۷ |
| `inst` | `{"kind":"inst","symbol":"MOV","api":28,"inputs":["D0"],"outputs":["D1"]}` | زنجیرهٔ ۱۱+۹+۱۲+۷ |
| `fbcall` | `{"kind":"fbcall","symbol":"FB_X","instance":"I1","inputs":[],"outputs":[]}` | زنجیرهٔ ۱۱+۸+۱۲+۷ |
| `branch` / `outbranch` | `{"kind":"branch","legs":[{"items":[...]}]}` | TYPE 5/6/29 |

جزئیات کامل در `docs/04-definition-format.md` و `schema/pou-definition.schema.json`.

---

## ۸) مثال فرضی کامل

فرض کنید کاربر یک خط تولید دارد و می‌خواهد برنامهٔ زیر ساخته و تحویل شود:

- شروع/توقف با `X0`/`X1` و خروجی `Y0`
- تایمر `T0` به‌مدت `K50`
- فراخوانی FB به نام `FB_MOTOR` با ورودی `RUN` و خروجی `ALARM`

### گام ۰ — هدف CPU

```json
{ "tool": "health" }
```

بخشی از پاسخ:

```json
{
  "ok": true,
  "target": { "requested": "DVP-ES2", "code": "ok", "resolved": "DVP-ES2", "group": "ES2" },
  "templates": { "fb": "calibration/SampleFbGuide.FBU", "program": "calibration/SampleProgram.MPU" }
}
```

### گام ۱ — بررسی دستگاه‌ها

```json
{ "tool": "device_range", "arguments": { "device": "T0", "targetCpu": "DVP-ES2" } }
```

و برای ترکیب بیت:

```json
{ "tool": "device_range", "arguments": { "device": "K4Y0", "targetCpu": "DVP-ES2" } }
```

### گام ۲ — تعریف Program

```json
{
  "name": "MAIN",
  "kind": "prg",
  "variables": [
    { "name": "MOTOR1", "type": "FB_MOTOR", "scope": "VAR" }
  ],
  "networks": [
    {
      "title": "start-stop",
      "root": [
        { "kind": "no", "device": "X0" },
        { "kind": "nc", "device": "X1" }
      ],
      "out": [ { "kind": "out", "device": "Y0" } ]
    },
    {
      "title": "timer",
      "root": [ { "kind": "no", "device": "Y0" } ],
      "out": [
        { "kind": "inst", "symbol": "TMR", "api": 257,
          "inputs": ["T0", "K50"], "outputs": [] }
      ]
    },
    {
      "title": "fb call",
      "root": [
        { "kind": "no", "device": "Y0" },
        { "kind": "fbcall", "symbol": "FB_MOTOR", "instance": "MOTOR1",
          "inputs": ["Y0"], "outputs": ["M10"] }
      ],
      "out": []
    }
  ]
}
```

زنجیرهٔ فراخوانی FB در `root` می‌ماند (اینجا `out` خالی است). اگر ENO لازم
دارید، فراخوانی را در `root` نگه دارید و کویل ENO را در `out` بگذارید.

### گام ۳ — اعتبارسنجی (اختیاری ولی توصیه‌شده)

```json
{
  "tool": "validate_definition",
  "arguments": {
    "content": "<همان JSON بالا به‌صورت رشته>",
    "name": "MAIN",
    "kind": "prg",
    "targetCpu": "DVP-ES2"
  }
}
```

پاسخ باید `ok: true` و `preflight.errors` خالی داشته باشد.

### گام ۴ — prepare_plan

```json
{
  "tool": "prepare_plan",
  "arguments": {
    "name": "MAIN",
    "kind": "prg",
    "targetCpu": "DVP-ES2",
    "content": "<همان JSON به‌صورت رشته>",
    "reason": "خط تولید بطری — نسخهٔ اول",
    "devicePlan": [
      { "address": "X0", "symbol": "START", "purpose": "دکمهٔ شروع" },
      { "address": "X1", "symbol": "STOP", "purpose": "دکمهٔ توقف" },
      { "address": "Y0", "symbol": "MOTOR", "purpose": "فرمان موتور" },
      { "address": "T0", "symbol": "DELAY", "purpose": "تایمر تأخیر" },
      { "address": "M10", "symbol": "ALARM", "purpose": "آلارم FB" }
    ],
    "fbInterfaces": [
      {
        "name": "FB_MOTOR",
        "inputs": [ { "name": "RUN", "type": "BOOL" } ],
        "outputs": [ { "name": "ALARM", "type": "BOOL" } ]
      }
    ]
  }
}
```

پاسخ (خلاصه):

```json
{
  "ok": true,
  "code": "prepared",
  "plan": { "planId": "plan_…", "planHash": "…", "targetCpu": "DVP-ES2" },
  "summary": "Wrote prgs/MAIN.json (… lines)",
  "next": "Call build_plan with planId plan_… and expectHash …."
}
```

### گام ۵ — build_plan

```json
{
  "tool": "build_plan",
  "arguments": { "planId": "plan_…", "expectHash": "…" }
}
```

در صورت موفقیت:

```json
{
  "ok": true,
  "code": "built",
  "summary": "Built MAIN: 3 network(s), 1 variable(s), verified round-trip.",
  "plan": {
    "status": "built",
    "build": {
      "srcPath": ".../mcp-staging/plan_…/MAIN.src.txt",
      "packagePath": ".../mcp-staging/plan_…/MAIN.MPU",
      "networks": 3,
      "variables": 1,
      "srcHash": "…",
      "packageHash": "…",
      "verified": true
    }
  },
  "next": "Call deliver_plan with approve=true after a human approves; …"
}
```

اگر گیت رد کند، `code` برابر `build-failed` و `cause` مثلاً `catalog-violation`
خواهد بود و `violations` کدهای دقیق را می‌دهد.

### گام ۶ — deliver_plan

```json
{
  "tool": "deliver_plan",
  "arguments": { "planId": "plan_…", "approve": true, "expectHash": "…" }
}
```

پاسخ:

```json
{
  "ok": true,
  "code": "delivered",
  "summary": "Delivered Program MAIN",
  "artifacts": [
    { "label": "MAIN.src.txt", "kind": "source", "path": "…/output/MAIN.src.txt" },
    { "label": "MAIN.MPU", "kind": "prg", "path": "…/output/MAIN.MPU" }
  ],
  "importOrder": [ "Import .FBU files first, then the .MPU program." ],
  "hashes": { "src": "…", "package": "…" }
}
```

در حالت `token`، قبل از deliver باید فایل تأیید ساخته شود:

```text
Ispsoft.Mcp.exe approve plan_…
```

### گام ۷ — بررسی نتیجه

```json
{ "tool": "read_build_output", "arguments": { "name": "MAIN", "planId": "plan_…" } }
```

---

## ۹) خواندن و تحلیل پکیج موجود (`.FBU`/`.MPU`)

اگر کاربر فایلی از ISPSoft دارد و می‌خواهد مدل آن را تحلیل کند:

1. فایل را در یک مسیر مجاز بگذارد (مثلاً `%LOCALAPPDATA%\ispsoft-fb-mcp\work\inbox`).
2. یا `ISPSOFT_ALLOW_OUTSIDE_READS=1` را در محیط سرور ست کند تا هر مسیر مطلق خوانده شود.
3. مدل با `decode_package` بخواند:

```json
{ "tool": "decode_package", "arguments": { "path": "inbox/MAIN.MPU", "includeText": true } }
```

```json
{ "tool": "decode_package", "arguments": { "path": "<workspace>\\Line1\\FB_MOTOR.FBU", "includeText": true } }
```

پاسخ شامل:

- `summary`: `Decoded MAIN.MPU (… bytes)`
- `detail`: entry، کد مدل PLC (هدر `0x10`)، اندازه‌ها، encryption، offset
- `POU summary`: نام، properties، توزیع scope متغیرها، تعداد شبکه‌ها
- در صورت `includeText=true`: متن کامل `.src` پس از `--- decoded text ---`

برای چند Program/FB، مدل باید برای هر فایل یک‌بار `decode_package` صدا بزند و
سپس ارتباط فراخوانی‌ها را تحلیل کند. فرمت‌های مستند: `.FBU`، `.MPU`، `.FCU`،
`.CLU`؛ تشخیص بر اساس محتوا است، پس یک کانتینر سازگار با پسوند متفاوت هم ممکن
است decode شود (در غیر این صورت `no-zip`).

### پروژهٔ ISPSoft (`.isp`/`.bak`)

پروژهٔ **محافظت‌نشده** یک هدر ۱۶۴ بایتی + جریان **DEFLATE خام** است (نه ZIP).
`decode_isp` CRC-32 و اندازه را بررسی می‌کند، کدپیج را تشخیص می‌دهد و
ویژگی‌های پروژه به‌همراه فهرست POUها را برمی‌گرداند.

```json
{ "tool": "decode_isp", "arguments": { "path": "<workspace>\\Line1\\Line1.isp" } }
```

فراخوانی اول سبک است (بدون متن منبع):

```json
{
  "ok": true,
  "summary": "Decoded Line1.isp: 12 program(s), 9 FB(s), 396243 source bytes",
  "project": {
    "name": "Line1", "plcFamily": "ES2", "ispSoftVersion": "3.25",
    "codePage": 1256, "sourceBytes": 396243, "pouCount": 21
  },
  "pous": [
    { "name": "PRG_05_AUTO", "type": "program", "language": 1,
      "networks": 42, "sourceLength": 60263 }
  ]
}
```

خواندن یک POU (مناسب پروژه‌های بزرگ):

```json
{ "tool": "decode_isp", "arguments": { "path": "<workspace>\\Line1\\Line1.isp", "pou": "FB_JACK" } }
```

پاسخ `pou.source` (بلوک کامل `<POU>...</POU>`)، `pou.networks`،
`pou.sourceLength` و `pou.truncated` را اضافه می‌کند. برای کل متن پروژه از
`includeText=true` همراه `offset`/`limit` استفاده کن. مسیر همان قواعد
`decode_package` را دارد و `ISPSOFT_ALLOW_OUTSIDE_READS=1` هر مسیر مطلق را
مجاز می‌کند. پروژه‌های رمزدار/قفل‌شده رمزگشایی نمی‌شوند.

دیکودر هم لِی‌اوت ۳.۲۵ (جدول `0x94`/`0x98`) و هم لِی‌اوت ثابت قدیمی `0xA4`
را پشتیبانی می‌کند.

---

## ۱۰) خطاهای رایج

| کد | معنا | راه‌حل |
|---|---|---|
| `write-disabled` | سرور readonly است | `ISPSOFT_MODE=write` |
| `approval-none` | حالت تأیید `none` | `client` یا `token` |
| `target-required` | target برابر `auto` | مدل دقیق بده |
| `target-ambiguous` | فقط گروه داده شده | مدل دقیق بده |
| `target-unknown` | مدل ناشناس | از `health.targets` انتخاب کن |
| `definition-exists` | تعریف متفاوت موجود است | `overwrite=true` |
| `device-plan-required` | Program بدون `devicePlan` | همهٔ آدرس‌ها را لیست کن |
| `device-plan-incomplete` | آدرس جامانده | آدرس‌های گزارش‌شده را اضافه کن |
| `fb-interface-required` | FB بدون interface | `fbInterfaces` بده |
| `plan-expired` | TTL گذشته | پلن جدید بساز |
| `plan-hash-mismatch` | `expectHash` غلط | هش درست را بده |
| `definition-changed` | فایل بعد از prepare عوض شد | `prepare_plan` دوباره |
| `not-built` | deliver قبل از build | `build_plan` |
| `output-exists` | فایل متفاوت در خروجی | `overwrite=true` |
| `approval-required` | `approve=true` نیست | پس از تأیید انسانی |
| `approval-token-required` | فایل تأیید نیست | `approve <planId>` |
| `no-zip` | فایل پکیج نیست | فایل درست بده |
| `not-isp` | کانتینر `.isp` پشتیبانی‌شده نیست | پروژهٔ محافظت‌نشده بده |
| `unsupported-method` | دادهٔ `.isp` DEFLATE نیست | نسخه/محافظت پروژه را بررسی کن |
| `bad-crc` | CRC متن پروژه نمی‌خواند | ISPSoft را ببند و پروژه را دوباره ذخیره کن |
| `isp-locked` | پروژه قفل/محافظت‌شده است | قفل را بردار یا ISPSoft را ببند |
| `unsupported-codepage` | کدپیج در دسترس نیست | کدپیج پروژه را بررسی کن |
| `bad-password` | رمز/ZipCrypto ناسازگار | فایل ISPSoft اصلی |
| `crc-mismatch` | داده خراب/ناقص | فایل را دوباره بگیر |
| `build-failed` | ساخت/گیت شکست خورد | `cause`/`violations` را بخوان |
| `invalid-args` | آرگومان جاافتاده/نامعتبر | آرگومان نام‌برده‌شده را اصلاح کن |
| `not-found` | تعریف/مصنوع/فایل وجود ندارد | نام/مسیر را بررسی یا اول لیست کن |
| `path-outside-workspace` | مسیر از ریشه‌های مجاز بیرون است | فایل را جابه‌جا کن یا خواندن بیرونی را فعال کن |
| `project-too-large` | ورودی از سقف ۶۴MB بزرگ‌تر است | فایل/پروژهٔ کوچک‌تر بده |
| `isp-too-large` | حجم بازشده از سقف تنظیم‌شده بیشتر است | روی هاست ۶۴بیتی `ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES` را بالا ببر |

خطاهای read-only معمولاً `hint`/`next` دارند؛ خطاهای پلن هم `cause` و
`hint` می‌دهند. `build_plan` علاوه بر `detail`، آرایه‌های واقعی
`violations`/`warnings` (گیت) یا `errors` (parse) را برمی‌گرداند.

---

## ۱۱) امنیت و محدودیت‌ها

- **stdout فقط پروتکل**؛ هیچ بنر/لاگ روی stdout نمی‌رود.
- **مسیرها محدود** هستند (`IsInside`) مگر `ISPSOFT_ALLOW_OUTSIDE_READS=1`.
- **نوشتن** فقط از `prepare/build/deliver` و با `ISPSOFT_MODE=write`؛
  `build_plan` فقط staging، `deliver_plan` فقط خروجی نهایی و دقیقاً دو فایل.
- **تأیید**: `deliver_plan` همیشه `approve=true` می‌خواهد؛ حالت `token` فایل
  یک‌بارمصرف هم لازم دارد.
- **بدون فرایند خارجی، شبکه یا تلمتری.**
- محدودیت‌ها: تعریف ≤ `ISPSOFT_MAX_DEFINITION_BYTES`، پکیج decode ≤ 64MB،
  متن decode ≤ ۲۰۰٬۰۰۰ کاراکتر.
- `ISPSOFT_ALLOW_OUTSIDE_READS` فقط خواندن `decode_package` را باز می‌کند، نه
  نوشتن را؛ برای محیط اشتراکی با احتیاط استفاده کنید.

---

## ۱۲) ارائهٔ تمیز در IDE

- `initialize.instructions` قرارداد ارائه را به مدل می‌دهد (زبان کاربر، جدول
  Markdown، پرهیز از JSON خام، مسیر پاسخ به سؤال CPU).
- هر ابزار `title` دارد؛ کلاینت می‌تواند آن را در UI نشان دهد.
- `hint` و `next` به مدل کمک می‌کنند خطا را درست کند و مرحلهٔ بعد را بداند.
- برای سؤال «دربارهٔ یک CPU»: `health` (فیلد `target` و `templates`) +
  `device_range` + در صورت نیاز `catalog`؛ سپس خلاصهٔ مدل/گروه، بازه‌ها، باند
  T/C، خانواده و template.
- `health.docs` فایل‌های گمشدهٔ read_doc را نشان می‌دهد و
  `health.definitionSchema` وجود و نسخهٔ draft اسکیما را گزارش می‌کند.

---

## ۱۳) مراجع

| موضوع | فایل |
|---|---|
| قرارداد ابزارها | `docs/02-tool-contract.md` |
| تنظیمات | `docs/03-config.md` |
| فرمت JSON تعریف | `docs/04-definition-format.md` |
| استقرار و امضا | `docs/05-deployment.md` |
| آزمون‌ها | `docs/07-testing.md` |
| اسکیما | `schema/pou-definition.schema.json` |

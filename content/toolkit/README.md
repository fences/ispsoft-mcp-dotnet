# ISPSoft Toolkit Snapshot

This directory contains the data snapshot used by the ISPSoft MCP server for
.NET. It is intentionally data-only: the server reads it, validates it, and
never executes anything from it.

## Overview

The snapshot supplies four kinds of information:

- the instruction catalog used by validation and help tools;
- model and device-range metadata used to resolve a target PLC;
- decoded calibration sources and ISPSoft packages used as golden fixtures;
- documentation that can be read through the `read_doc` tool.

Keeping the data separate from the compiled server makes the catalog easy to
inspect, diff and update. The server binary contains the algorithms; the
snapshot contains the knowledge about instructions, operands and devices.

## Directory layout

```text
content/toolkit/
├─ README.md
├─ catalog/
├─ calibration/
├─ docs/
└─ tools/
```

The `tools/` directory is a placeholder for external reference tooling. The
published snapshot does not bundle reference scripts; only this README is kept
so the directory remains present for health checks.

## Catalog data

The `catalog/` directory contains machine-readable JSON and CSV files:

- `ispsoft-3.22.json` — the main instruction catalog. Each entry records the
  mnemonic, Delta API number, source type, operand roles and verification state.
- `instruction-families.csv` — the instruction-family table used to reject
  instructions that are not valid for the selected CPU family.
- `operand-constraints.json` — operand counts, widths and constant-value ranges.
- `help-index.json` — operand kind, accepted device ranges and constant support
  for documented instructions.
- `documented-instructions.json` — documentation-only inventory derived from the
  help system. It is never used to build a package.
- `special-registers.json` — M/D special-register descriptions for lookup.
- `special-register-map.json` — curated clock and flag mapping for supported
  model groups.
- `device-ranges.json` — device bands for X, Y, M, S, T, C and D per family.
- `plc-models.json` — the header model code to model/group mapping.
- `api-catalog-dvp.json` — the vendor API catalog used for cross-checking.

The catalog is the source of truth for instruction metadata. The server never
guesses a `TYPE`, `SYMB` or API number; an instruction must be verified in the
catalog before a build can use it.

## Calibration data

The `calibration/` directory holds paired artefacts:

- `.src.txt` files are decoded POU sources;
- `.FBU` and `.MPU` files are real ISPSoft packages;
- `model-codes/` contains one package per observed model code;
- `README.md` explains the calibration workflow.

The test suite encodes JSON definitions and compares the result byte-for-byte
with the matching `.src.txt`. It also decodes packages and verifies the decoded
source, the vendor header and the model code. These fixtures are golden data:
they protect the encoder, decoder and gate from accidental format changes.

## Documentation

The `docs/` directory contains format and authoring documentation:

- `01-container-format.md` — package container and ZipCrypto layout.
- `02-source-format.md` — POU source text and node encoding.
- `03-ladder-model.md` — ladder graph, branches and output rules.
- `04-element-catalog.md` — readable element catalog.
- `05-authoring-guide.md` — step-by-step POU authoring workflow.
- `06-unknown-element-protocol.md` — what to do when an element is unknown.
- `07-troubleshooting.md` — common errors and remedies.
- `08-program-format.md` — Program-specific rules.
- `20-INSTRUCTION-FAMILIES.md` — family coverage and update notes.
- `21-OPERAND-CONSTRAINTS.md` — operand constraint coverage.

These files are available through the `read_doc` MCP tool. Large documents return
a table of contents first; callers then request a section or an offset slice.

## What the server does with this snapshot

The server uses the snapshot in three ways:

1. **Lookup.** `catalog`, `help`, `device_range` and `special_register` read the
   catalog and return structured answers.
2. **Validation.** `validate_definition`, `validate_source` and `build_plan` use
   the catalog, families, operand constraints and device ranges to reject
   invalid POUs before delivery.
3. **Documentation.** `read_doc` serves the files under `docs/` and the README
   files in this tree.

The snapshot is never executed. There is no script host, no dynamic assembly
loading and no network access tied to this data.

## Integrity and updates

When the catalog changes, keep the following in sync:

- the instruction entry in `catalog/ispsoft-3.22.json`;
- the readable entry in `docs/04-element-catalog.md`;
- a calibration fixture under `calibration/` when byte-level behaviour changes;
- the relevant family or operand-constraint table.

Run the full test suite after any update. A catalog change that is not covered
by a fixture should be treated as unverified.

## Support and reporting

When reporting a catalog, encoding or decoding issue, include the affected POU
name, the target CPU model, the exact instruction mnemonic and the expected
result. For byte-level differences, attach the decoded `.src.txt` and the
package that produced it, and state the offset of the first differing byte.
For gate failures, include the stable issue code returned by the server so the
rule can be located quickly. Reports that include a minimal fixture are much
easier to verify than reports that only describe the symptom.

Changes to the catalog must be reproducible. State which source produced the
entry and whether the entry is verified by a real ISPSoft package. Do not mark
an instruction as verified merely because it appears in a help page; verified
status requires a calibration fixture that exercises the encoder and decoder.

## پشتیبانی و گزارش

هنگام گزارش مشکل کاتالوگ، کدگذاری یا دیکود، نام POU، مدل CPU هدف، mnemonic دقیق
دستور و نتیجهٔ مورد انتظار را ذکر کنید. برای اختلاف بایتی، متن `.src.txt`
دیکودشده و بستهٔ مبدأ را پیوست کنید و offset اولین بایت متفاوت را بنویسید. برای
خطای gate، کد پایدار برگشتی سرور را ذکر کنید تا قاعده سریع پیدا شود. گزارشی که
یک fixture حداقلی دارد بسیار ساده‌تر از گزارشی است که فقط نشانه را توصیف می‌کند.

تغییر کاتالوگ باید بازتولیدپذیر باشد. بنویسید هر ورودی از کدام منبع آمده و آیا با
یک بستهٔ واقعی ISPSoft تأیید شده است. صرفِ دیده‌شدن یک دستور در صفحهٔ راهنما آن را
verified نمی‌کند؛ وضعیت verified به fixture کالیبراسیونی نیاز دارد که انکودر و
دیکودر را واقعاً تمرین دهد.

## License and trademark

The server source is licensed under Apache-2.0. ISPSoft is a product of Delta
Electronics; this project is an independent integration and is not affiliated
with or endorsed by Delta Electronics.

---

# دادهٔ همراه ISPSoft

این پوشه دادهٔ مورد استفادهٔ سرور MCP آی‌اس‌پی‌سافت برای دات‌نت را نگه می‌دارد.
این داده فقط داده است: سرور آن را می‌خواند، اعتبارسنجی می‌کند و هیچ‌گاه چیزی از
آن را اجرا نمی‌کند.

## نمای کلی

این مجموعه چهار نوع اطلاعات را تأمین می‌کند:

- کاتالوگ دستورها برای اعتبارسنجی و ابزارهای راهنما؛
- فرادادهٔ مدل و بازهٔ دستگاه‌ها برای تشخیص PLC هدف؛
- متن‌های کالیبراسیون و بسته‌های واقعی ISPSoft به‌عنوان fixture طلایی؛
- مستنداتی که ابزار `read_doc` آن‌ها را می‌خواند.

جدا نگه‌داشتن داده از باینری باعث می‌شود کاتالوگ قابل بازبینی، diff و به‌روزرسانی
باشد. الگوریتم‌ها در برنامه‌اند و دانش مربوط به دستورها، عملوندها و دستگاه‌ها در
این snapshot قرار دارد.

## ساختار پوشه‌ها

```text
content/toolkit/
├─ README.md
├─ catalog/
├─ calibration/
├─ docs/
└─ tools/
```

پوشهٔ `tools/` جایگاه ابزارهای مرجع خارجی است. نسخهٔ منتشرشده اسکریپت مرجع
همراه ندارد؛ فقط همین README می‌ماند تا پوشه برای بررسی سلامت وجود داشته باشد.

## دادهٔ کاتالوگ

پوشهٔ `catalog/` شامل فایل‌های JSON و CSV ماشین‌خوان است:

- `ispsoft-3.22.json` — کاتالوگ اصلی دستورها؛ هر ورودی mnemonic، شمارهٔ Delta API،
  نوع مبدأ، نقش عملوندها و وضعیت تأیید را ثبت می‌کند.
- `instruction-families.csv` — جدول خانوادهٔ دستورها برای رد دستورهای ناسازگار با
  خانوادهٔ CPU انتخاب‌شده.
- `operand-constraints.json` — تعداد، عرض و بازهٔ مقدار ثابت عملوندها.
- `help-index.json` — نوع عملوند، بازهٔ دستگاه مجاز و پشتیبانی از ثابت برای
  دستورهای مستندشده.
- `documented-instructions.json` — فهرست فقط‌مستنداتی از سیستم راهنما؛ هرگز برای
  ساخت بسته استفاده نمی‌شود.
- `special-registers.json` — توضیح رجیسترهای ویژهٔ M/D برای جست‌وجو.
- `special-register-map.json` — نگاشت ساعت و فلگ برای گروه‌های مدل پشتیبانی‌شده.
- `device-ranges.json` — بازهٔ X، Y، M، S، T، C و D برای هر خانواده.
- `plc-models.json` — نگاشت کد مدل هدر به مدل/گروه.
- `api-catalog-dvp.json` — کاتالوگ API وندور برای تطبیق متقابل.

کاتالوگ منبع حقیقت فرادادهٔ دستورهاست. سرور هیچ‌وقت `TYPE`، `SYMB` یا شمارهٔ API
را حدس نمی‌زند؛ دستور باید در کاتالوگ تأیید شده باشد تا ساخت بتواند از آن استفاده کند.

## دادهٔ کالیبراسیون

پوشهٔ `calibration/` شامل جفت‌های داده است:

- فایل‌های `.src.txt` متن POU دیکودشده‌اند؛
- فایل‌های `.FBU` و `.MPU` بسته‌های واقعی ISPSoft هستند؛
- `model-codes/` برای هر کد مدل مشاهده‌شده یک بسته دارد؛
- `README.md` روند کالیبراسیون را توضیح می‌دهد.

تست‌ها تعریف JSON را انکود می‌کنند و خروجی را بایت‌به‌بایت با `.src.txt` متناظر
مقایسه می‌کنند. بسته‌ها هم دیکود می‌شوند و متن، هدر و کد مدل بررسی می‌شود. این
fixtureها دادهٔ طلایی‌اند و از تغییر تصادفی قالب جلوگیری می‌کنند.

## مستندات

پوشهٔ `docs/` مستندات قالب و ساخت را دارد:

- `01-container-format.md` — قالب بسته و ZipCrypto.
- `02-source-format.md` — متن POU و کدگذاری گره‌ها.
- `03-ladder-model.md` — گراف نردبان، شاخه‌ها و قواعد خروجی.
- `04-element-catalog.md` — کاتالوگ خوانای عناصر.
- `05-authoring-guide.md` — راهنمای گام‌به‌گام ساخت POU.
- `06-unknown-element-protocol.md` — رویهٔ عنصر ناشناخته.
- `07-troubleshooting.md` — خطاهای رایج و راه‌حل.
- `08-program-format.md` — قواعد مخصوص Program.
- `20-INSTRUCTION-FAMILIES.md` — پوشش خانواده‌ها و یادداشت به‌روزرسانی.
- `21-OPERAND-CONSTRAINTS.md` — پوشش محدودیت عملوندها.

این فایل‌ها از طریق ابزار `read_doc` در دسترس‌اند. اسناد بزرگ ابتدا فهرست
بخش‌ها را برمی‌گردانند و سپس می‌توان یک بخش یا بازهٔ offset را خواند.

## استفادهٔ سرور از snapshot

سرور در سه جا از این داده استفاده می‌کند:

1. **جست‌وجو:** ابزارهای `catalog`، `help`، `device_range` و `special_register`.
2. **اعتبارسنجی:** `validate_definition`، `validate_source` و `build_plan`.
3. **مستندات:** `read_doc` فایل‌های `docs/` و READMEهای این درخت را می‌خواند.

این snapshot هرگز اجرا نمی‌شود. هیچ زمان‌اجرای اسکریپت، بارگذاری اسمبلی پویا یا
دسترسی شبکه‌ای به این داده وابسته نیست.

## یکپارچگی و به‌روزرسانی

هنگام تغییر کاتالوگ، این موارد را هم‌زمان نگه دارید:

- ورودی دستور در `catalog/ispsoft-3.22.json`؛
- ورودی خوانا در `docs/04-element-catalog.md`؛
- یک fixture کالیبراسیون وقتی رفتار بایتی تغییر می‌کند؛
- جدول خانواده یا محدودیت عملوند مربوطه.

بعد از هر تغییر، مجموعهٔ کامل تست‌ها را اجرا کنید. تغییر کاتالوگ بدون fixture
پوشش‌داده‌شده باید تأییدنشده تلقی شود.

## مجوز و علامت تجاری

سورس سرور با مجوز Apache-2.0 منتشر می‌شود. ISPSoft محصول Delta Electronics است؛
این پروژه یک یکپارچه‌سازی مستقل است و وابستگی یا تأییدیه‌ای از سوی Delta
Electronics ندارد.

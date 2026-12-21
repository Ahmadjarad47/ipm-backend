# الجزء 14: مطابقة OpenProject — المرحلة 1

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (وافق صاحب المشروع على المواصفة 2026-12-19؛ المراحل 1–5 منفّذة). التعديلات أثناء التنفيذ بالقسم 11.
> بيعتمد على: 04 (المشاريع)، 05 (عناصر العمل)، 05d (التخزين وخدمة الملفات)، 08 (الإشعارات)، 09 (إعدادات المرفقات) — كلها مُسلَّمة.
> المرجع (للفهم فقط): قاعدة بيانات OpenProject 17 على السيرفر (`openproject-db-1`، قراءة فقط)، جرد 2026-12-19.

## 1. الهدف

صاحب المشروع قرّر ننقل **كل** بيانات OpenProject لـ IPM، ونمسح بيانات IPM الحالية. قبل النقل لازم IPM يكون فيه مكان
**أصلي** (مش نص بالوصف) لكل شي مستعمل بـ OpenProject. هالجزء هو المرحلة 1 من 3، وفيه ثماني ميزات ناقصة، كلها مستعملة فعلاً
بالبيانات:

| # | الميزة | بـ OpenProject اليوم |
|---|---|---|
| 14.1 | المشاريع الفرعية | 5 مشاريع تحت 3 آباء |
| 14.2 | حقول مخصصة للمشروع (بأقسام) | 8 حقول، 223 قيمة: رقم المشروع، مدير المشروع، الراعي، نوع المشروع، الأقسام، المرحلة، الأولوية، تاريخ الإنجاز المستهدف |
| 14.3 | حالة سير المشروع (Health) مع شرح | 24 مشروع: على المسار 18، لم يبدأ 5، منتهي 1 |
| 14.4 | مرفقات على العمل نفسه | 159 ملف (91 MB)، منها فيديو MP4 |
| 14.5 | المسؤول (Accountable) | 201 عمل من 288 |
| 14.6 | المتابعون (Watchers) | 288 (كاتب كل عمل بيتابعه تلقائياً) |
| 14.7 | العمل بالساعات، المتبقي، ونسبة الإنجاز (حسب الحالة) | 116 عمل بتقدير، 252 بنسبة، والنسبة مربوطة بالحالة |
| 14.8 | الإصدارات (Versions) | 6 إصدارات بمشروع «مرصاد الإسلام-أندرويد»، و10 أعمال مربوطة |

**بعد هالجزء:** المرحلة 2 (تسجيل الوقت، سجل التغييرات، التفاعلات، المجموعات، أكتر من دور للعضو، سير عمل حسب الدور)،
المرحلة 3 (الاجتماعات، المستندات، اللوحات والفلاتر المحفوظة، الإشعارات القديمة)، وبعدها **جزء النقل نفسه** (أداة استيراد
قابلة للإعادة + كلمات سر bcrypt + المسح والنقل على الإنتاج).

## 2. الجداول

| الجدول | الأعمدة | القيود |
|---|---|---|
| `projects.projects` (تعديل) | + `parent_id uuid null`، + `fields jsonb` (افتراضي `{}`)، + `health varchar(16) null`، + `health_note varchar(4000) not null default ''`، + `health_updated_at`، + `health_updated_by` | FK `parent_id` ذاتي (`RESTRICT`)، CHECK `parent_id ≠ id`، فهرس `parent_id`؛ CHECK `health` من `on-track at-risk off-track not-started finished discontinued` |
| `config.project_field_sections` (جديد) | `id`، `name`، `sort_order`، `is_active` + الأختام + `xmin` | `name` فريد (بعد التطبيع)؛ `sort_order ≥ 0` |
| `config.project_fields` (جديد) | `id`، `key`، `label`، `type`، `is_multiple`، `is_required`، `section_id null`، `sort_order`، `options jsonb` (`[{value,label}]`)، `hint`، `min`، `max`، `is_active` + الأختام + `xmin` | `key` فريد `^[a-z][a-z0-9_]{1,30}$` وثابت؛ `type` من `text number date boolean select user`؛ `is_multiple` مسموح بس لـ `select` و`user` (CHECK)؛ FK `section_id` |
| `work.work_items` (تعديل) | + `accountable_id uuid null`، + `version_id uuid null`، + `estimate_hours numeric(8,2) null`، + `remaining_hours numeric(8,2) null`، + `progress_percent smallint null` | FK `accountable_id` → المستخدمين، FK `version_id` → `projects.versions` (`RESTRICT`)؛ CHECK الساعات ≥ 0 و≤ 99999؛ CHECK `remaining ≤ estimate` عند وجودهما؛ CHECK النسبة 0–100؛ فهارس على `accountable_id` و`version_id` |
| `config.statuses` (تعديل) | + `progress_percent smallint null` | CHECK 0–100؛ ذو معنى لحالات العمل فقط |
| `config.system_settings` (تعديل) | + `progress_mode varchar(16) not null default 'manual'` | CHECK من `manual status` |
| `work.work_item_attachments` (جديد) | `id`، `work_item_id`، `project_id`، `file_name`، `content_type`، `size_bytes`، `sha256`، `storage_key`، `description varchar(500)`، `uploaded_by`، `deleted_at`، `deleted_by` + الأختام | FK للعمل والمشروع والرافع؛ `storage_key` فريد؛ CHECK الحجم > 0؛ فهرس `(work_item_id) where deleted_at is null` |
| `work.work_item_watchers` (جديد) | `id`، `work_item_id`، `user_id`، `created_at`، `created_by` | `(work_item_id, user_id)` فريد؛ FK للعمل (`CASCADE`) والمستخدم؛ فهرس `user_id` |
| `projects.versions` (جديد) | `id`، `project_id`، `name`، `description`، `start_date null`، `due_date null`، `status`، + الأختام + `xmin` | `(project_id, normalized name)` فريد؛ `name` 1–60؛ CHECK `status` من `open locked closed`؛ CHECK `due ≥ start`؛ FK للمشروع (`RESTRICT`) |

- **الحقول المخصصة للمشروع عمود `fields jsonb` بالمشروع** (متل حقول العمل بالجزء 05): `{ key: value }`؛ القيمة المتعددة مصفوفة.
  تعديلها بيغيّر ETag المشروع وبيبين كامل بسجل التدقيق.
- **المرفقات** على نفس خدمة التخزين (05d)، بمفتاح `work-items/yyyy/MM/<id>`. حذف المرفق ناعم (بيضل بالتخزين وبالتدقيق).
- **المتابعون جدول مش عمود** لأن «اللي عم تابعها» استعلام بالمستخدم، وما بدنا كل متابعة تغيّر ETag العمل.
- **الإصدار تابع لمشروع واحد** (OpenProject فيه مشاركة الإصدار مع مشاريع تانية، بس كل البيانات `none`).

## 3. الصلاحيات

مفتاح جديد واحد: **`versions.manage`** (مشروع) — إنشاء الإصدارات وتعديلها وحذفها. بينضاف لدور «مدير مشروع» المبني، ودايماً لمدير النظام.

| العملية | الصلاحية |
|---|---|
| تعريف حقول المشروع وأقسامها | `settings.manage` (نظام) |
| تعبئة حقول مشروع، حالة السير، الأب | `projects.edit` (مشروع) — وللأب كمان `projects.edit` على الأب الجديد |
| قراءة حقول المشروع والإصدارات والمتابعين والمرفقات | رؤية المشروع (`projects.view` / `tasks.view`) |
| رفع مرفق على عمل | `files.upload` |
| تنزيل مرفق | `files.download` |
| حذف مرفق | `files.delete`، أو رافعه نفسه ومعه `files.upload` |
| المسؤول، الإصدار، الساعات، النسبة | `tasks.edit` (والمسؤول `tasks.assign` متل المكلّفين) |
| أتابع / ما عاد أتابع (لنفسي) | `tasks.view` |
| تعديل متابعين غيري | `tasks.edit` |
| الإصدارات | قراءة: رؤية المشروع؛ كتابة: `versions.manage` |
| وضع حساب النسبة ونسبة كل حالة | `settings.manage` / `statuses.manage` |

## 4. قواعد العمل

| # | القاعدة | الخطأ |
|---|---|---|
| R1 | **الأب:** مشروع موجود ومرئي للمستخدم ومعه عليه `projects.edit`، غير مؤرشف، بدون حلقة (لا نفسه ولا أحد أحفاده)؛ `null` بيشيله. ما في حد للعمق | 422 `Project.ParentInvalid` / `Project.ParentCycle` / `Project.ParentArchived` |
| R2 | **رؤية الأب والأبناء مستقلة:** كل مشروع بأعضائه. المشروع الفرعي بيرجع `parentId` و`parentName` بس إذا الأب مرئي للمستخدم، وإلا `parentName = null` | — |
| R3 | **أرشفة أب** عنده أبناء غير مؤرشفين ممنوعة (بتسمّيهم)؛ واستعادة ابن تحت أب مؤرشف ممنوعة | 422 `Project.HasActiveChildren` / `Project.ParentArchived` |
| R4 | **حقول المشروع** بتتحقق بتعريفها (متل 05 R5): المطلوب مش فاضي، `number` ضمن الحدود، `select` من الخيارات، `date` `yyyy-MM-dd`، `user` مستخدم موجود، `text` ≤ 2000؛ **المتعدد** مصفوفة بدون تكرار؛ مفتاح غير معرّف أو معطّل مرفوض (إلا قيمة محفوظة سابقاً). الحقل المطلوب بينفحص عند تعديل الحقول، مش عند تعديل باقي المشروع | 400 `Project.FieldsInvalid` + `errors` بـ `fields.<key>` |
| R5 | **تعريف الحقل:** المفتاح والنوع ثابتين بعد الإنشاء؛ خيار `select` مستعمل بمشروع ما بينشال (بيتعطّل الحقل أو بيتغيّر اسمه بس)؛ الحقل ما بينحذف، بيتعطّل | 422 `ProjectField.OptionInUse`، 409 `ProjectField.KeyTaken` |
| R6 | **حالة السير:** قيمة من الستة أو `null`، والشرح ≤ 4000؛ مستقلة عن حالة المشروع (دورة الحياة) وما بتمر بسير عمل ولا موافقة. بينحفظ مين وأيمتى عدّلها | 400 |
| R7 | **رفع مرفق على عمل:** العمل مرئي وغير مؤرشف ومشروعه غير مؤرشف؛ 1–10 ملفات بالطلب؛ الحجم والنوع من الإعدادات (09)؛ الاسم بينظّف (05d R6)؛ الكل أو ولا شي (05d R7) | 403 / 404 / 422 `WorkItem.Archived`، 400 `Attachment.TooMany` / `TooLarge` / `Empty` / `TypeNotAllowed`، 503 `File.StorageUnavailable` |
| R8 | **تنزيل مرفق:** نفس قواعد 05d R9 (nosniff، الصور inline بـ `?inline=true`، الباقي attachment) + **الفيديو `mp4 webm`** بنوعه الصحيح وبيدعم `Range` للتشغيل بالمتصفح؛ كل تنزيل بيتسجّل بالتدقيق | 403 / 404 `Attachment.NotFound` |
| R9 | **حذف مرفق** ناعم؛ مسموح بمشروع غير مؤرشف | 403، 422 |
| R10 | **المسؤول:** مستخدم نشط وعضو بالمشروع، أو `null`. مستقل عن المكلّفين (ممكن يكون نفس الشخص) | 400 `WorkItem.AccountableInvalid` |
| R11 | **المتابعون:** مستخدم نشط بيقدر يشوف العمل؛ **كاتب العمل بيتابعه تلقائياً عند الإنشاء**؛ المتابعة ما بتغيّر ETag العمل. لما بيطلع المستخدم من المشروع بتضل متابعته بس ما بيوصله إشعار | 400 `WorkItem.WatchersInvalid` |
| R12 | **إشعارات المتابعين:** المتابع بيوصله (داخل التطبيق وتيليغرام حسب 08/11) لما تتغيّر حالة العمل، ولما ينضاف تعليق (نوع إشعار جديد `work-item.commented`)، ما عدا صاحب الفعل نفسه وبدون تكرار مع المكلّفين | — |
| R13 | **الساعات:** `estimateHours` و`remainingHours` ≥ 0 و≤ 99999 بخانتين عشريتين، والمتبقي ≤ التقدير | 400 `WorkItem.HoursInvalid` |
| R14 | **نسبة الإنجاز:** بوضع `manual` بتنكتب يدوياً 0–100؛ بوضع `status` **بتنحسب من نسبة الحالة** (`statuses.progress_percent`) وأي قيمة يدوية بتنرفض، وبتتحدّث تلقائياً مع كل انتقال حالة. وضع OpenProject الحالي هو `status` | 422 `WorkItem.ProgressIsStatusBased` |
| R15 | **مجاميع الأب** (للقراءة): العمل اللي عنده أبناء بيرجع `totals: { estimateHours, remainingHours, progressPercent }` محسوبة على كل أحفاده غير المؤرشفين، والنسبة **متوسط مرجّح بالساعات** (متل `work_weighted_average` بـ OpenProject)؛ بدون ساعات ← متوسط بسيط | — |
| R16 | **الإصدار:** الاسم 1–60 فريد بالمشروع، التواريخ صالحة، الحالة `open` / `locked` / `closed`. ما بينحذف إذا عليه أعمال. المشروع المؤرشف للقراءة | 409 `Version.NameTaken`، 422 `Version.InUse` / `Version.ProjectArchived` |
| R17 | **ربط عمل بإصدار:** الإصدار من نفس المشروع، وحالته `open` (المقفل والمغلق ما بيقبلوا أعمال جديدة، بس اللي مربوط بيضل) | 422 `WorkItem.VersionInvalid` / `WorkItem.VersionNotOpen` |
| R18 | **تقدّم الإصدار** (للقراءة): عدد الأعمال المربوطة، المنجزة، والنسبة | — |

## 5. الروابط (`/api/v1`)

| الرابط | الصلاحية | الطلب ← الرد | ملاحظات |
|---|---|---|---|
| `POST /projects` (تعديل) | كما هو | + `parentId?`، + `fields?` | R1، R4 |
| `GET /projects` (تعديل) | كما هو | + فلاتر `parentId`، `topLevel=true` | الرد فيه `parentId`، `parentName`، `childCount`، `health` |
| `GET /projects/{id}` (تعديل) | كما هو | الرد + `parentId`، `parentName`، `children:[{id,code,name}]` (المرئية)، `fields`، `health`، `healthNote`، `healthUpdatedAt`، `healthUpdatedBy` | ETag |
| `PUT /projects/{id}/parent` | `projects.edit` | `{ parentId: Guid? }` | If-Match؛ R1 |
| `PUT /projects/{id}/fields` | `projects.edit` | `{ fields: { key: value } }` (كامل) | If-Match؛ R4 |
| `PUT /projects/{id}/health` | `projects.edit` | `{ health, note }` | If-Match؛ R6 |
| `GET /project-fields` | مسجّل | ← `{ sections:[...], fields:[...] }` | للنموذج والعرض |
| `POST /project-fields` / `PUT /project-fields/{id}` | `settings.manage` | تعريف الحقل | If-Match بالتعديل؛ R5 |
| `POST /project-field-sections` / `PUT /project-field-sections/{id}` | `settings.manage` | `{ name, sortOrder, active }` | If-Match بالتعديل |
| `GET /projects/{id}/versions` | رؤية المشروع | ← `[{ id, name, description, startDate, dueDate, status, workItemCount, doneCount, percent, version }]` | R18 |
| `POST /projects/{id}/versions` | `versions.manage` | `{ name, description?, startDate?, dueDate?, status? }` ← 201 | R16 |
| `PUT /versions/{id}` | `versions.manage` | نفس الحقول | If-Match؛ R16 |
| `DELETE /versions/{id}` | `versions.manage` | 204 | If-Match؛ R16 |
| `POST /work-items` / `PUT /work-items/{id}` (تعديل) | كما هو | + `accountableId?`، `versionId?`، `estimateHours?`، `remainingHours?`، `progressPercent?` | R10، R13، R14، R17 |
| `GET /work-items` (تعديل) | كما هو | + فلاتر `accountableId`، `versionId`، `watchedByMe=true`؛ ترتيب `progress` | الرد فيه الحقول الجديدة |
| `GET /work-items/{id}` (تعديل) | كما هو | + `accountableId`، `versionId`، الساعات، النسبة، `totals`، `watcherCount`، `isWatching`، `attachmentCount` | R15 |
| `GET /work-items/{id}/watchers` | `tasks.view` | ← `[{ userId, name, since }]` | |
| `POST /work-items/{id}/watch` / `DELETE /work-items/{id}/watch` | `tasks.view` | 204 | لنفسي |
| `PUT /work-items/{id}/watchers` | `tasks.edit` | `{ userIds: [] }` (كامل) | R11 |
| `GET /work-items/{id}/attachments` | `tasks.view` | ← `[{ id, fileName, contentType, size, description, uploadedBy, uploadedByName, createdAt }]` | الأقدم أولاً |
| `POST /work-items/{id}/attachments` | `files.upload` | `multipart/form-data`: `files` (1–10)، `description?` ← 201 بالقائمة | R7 |
| `GET /work-items/{id}/attachments/{aid}` | `files.download` | `?inline=true` ← المحتوى | R8، يدعم `Range` |
| `DELETE /work-items/{id}/attachments/{aid}` | `files.delete` أو الرافع | 204 | R9 |
| `PUT /settings` (تعديل) | `settings.manage` | + `progressMode` | |
| `PUT /statuses/{id}` (تعديل) | `statuses.manage` | + `progressPercent?` | لحالات العمل |

الأخطاء problem+json بالعربي متل باقي الأجزاء.

## 6. البيانات الأولية

- **دايماً:** صلاحية `versions.manage` بدور «مدير مشروع» المبني (بتنضاف إذا ناقصة، متل `GrantMissing` لمدير النظام)؛ وضع النسبة `manual` للتركيبات الجديدة. ما في حقول مشروع افتراضية.
- **بالتطوير فقط (`Seed:Demo`):** `SSP` مشروع فرعي تحت `ERP`؛ قسمين وأربع حقول مشروع (نص، قائمة متعددة، مستخدم، تاريخ) معبّاية بـ ERP؛ حالة سير لـ ERP و SSP؛ إصدارين بـ ERP (واحد مربوط بعملين)؛ مسؤول وساعات على كم عمل؛ ملف مرفق على عمل؛ متابعين.
- **حقل `estimate_hours` المخصص بنوع «مهمة» (من 02):** بيضل بالبذرة الحالية لعدم كسر بيانات قائمة، بس الواجهة بتعرض الساعات الأصلية. (ببيانات OpenProject المنقولة ما بنستعمله.)

## 7. سيناريوهات القبول

1. **الأب (R1):** ربط `SSP` تحت `ERP` ← 200 و`GET ERP` فيه `SSP` بـ `children`؛ ربط `ERP` تحت `SSP` ← 422 `ParentCycle`؛ أب مؤرشف ← 422؛ مستخدم ما عنده `projects.edit` على الأب ← 403.
2. **الرؤية (R2):** عضو بـ `SSP` بس بيشوف `parentId` بدون `parentName`، وما بيشوف `ERP` بالقائمة.
3. **الأرشفة (R3):** أرشفة `ERP` و`SSP` غير مؤرشف ← 422 باسم `SSP`؛ أرشفة `SSP` أولاً ثم `ERP` ← 200؛ استعادة `SSP` و`ERP` مؤرشف ← 422.
4. **حقول المشروع (R4):** حفظ قيم صحيحة (قائمة متعددة، مستخدم، تاريخ) ← 200 وبتظهر بـ `GET`؛ خيار مش موجود ← 400 بـ `fields.department`؛ تكرار بالمتعدد ← 400؛ حقل مطلوب فاضي ← 400؛ `PUT /projects/{id}` العادي ما بيفشل بسبب حقل مطلوب فاضي.
5. **تعريف الحقول (R5):** مفتاح مكرر ← 409؛ تغيير النوع ← 422؛ شيل خيار مستعمل ← 422؛ مستخدم بدون `settings.manage` ← 403.
6. **حالة السير (R6):** `at-risk` مع شرح ← 200 ومحفوظ مين وأيمتى؛ قيمة غلط ← 400؛ ما بتتأثر حالة المشروع.
7. **المرفقات (R7–R9):** رفع ملفين (PDF و MP4) ← 201؛ القائمة بترجعهم؛ تنزيل الـ MP4 بـ `Range: bytes=0-99` ← 206 بـ 100 بايت و`video/mp4`؛ 11 ملف ← 400؛ قارئ بدون `files.download` ← 403؛ رافع بيحذف ملفه بدون `files.delete` ← 204، وغيره ← 403؛ بعد الحذف التنزيل ← 404؛ عمل مؤرشف ← 422؛ التخزين واقف ← 503 وما في سطر.
8. **المسؤول (R10):** عضو نشط ← 200 وفلتر `accountableId` بيرجعه؛ غير عضو ← 400؛ بدون `tasks.assign` ← 403.
9. **المتابعون (R11، R12):** إنشاء عمل ← كاتبه بالمتابعين؛ `watch` و`unwatch` ما بيغيّروا ETag العمل؛ `watchedByMe=true` بيرجع اللي بتابعها؛ تعليق من `reem` على عمل بتابعه `fahad` ← إشعار `work-item.commented` لـ `fahad` وما بيوصل لـ `reem`؛ انتقال حالة ← إشعار للمتابع بدون تكرار لو هو مكلّف كمان.
10. **الساعات (R13):** متبقي أكبر من التقدير ← 400؛ سالب ← 400؛ `12.5` بينحفظ.
11. **النسبة (R14):** بوضع `manual` بتنحفظ 35؛ بعد تحويل الوضع لـ `status` وإعطاء «قيد التنفيذ» 40%: انتقال العمل لـ «قيد التنفيذ» ← النسبة 40، وإرسال نسبة يدوية ← 422.
12. **المجاميع (R15):** أب عنده ابنين (4 ساعات 100% و 6 ساعات 50%) ← `totals.progressPercent = 70`، `estimateHours = 10`.
13. **الإصدارات (R16–R18):** إنشاء `1.0.4` ← 201؛ تكرار الاسم ← 409؛ ربط عمل ← 200 وتقدّم الإصدار بيتحدث؛ ربط بإصدار من مشروع تاني ← 422؛ ربط بإصدار `closed` ← 422؛ حذف إصدار عليه أعمال ← 422؛ عضو بدون `versions.manage` ← 403.
14. تعديل بـ ETag قديم ← 412، بدون `If-Match` ← 428 (المشروع، الحقول، الأب، السير، الإصدار، العمل).
15. `dotnet test` ناجح، الـ migration بتنطبق على قاعدة فاضية **وعلى نسخة من قاعدة الإنتاج الحالية**، الروابط ظاهرة بـ `/docs`، و`docs/http/14-openproject-parity.http` فيه مثال لكل رابط.

## 8. قرارات

**حسمها صاحب المشروع (2026-12-19):**
- ننقل كل OpenProject لـ IPM، وكل ناقص بينبنى كميزة أصلية مش كنص.
- المشاريع الفرعية بتضل مشاريع مستقلة مع ربط الأب.
- ترتيب المراحل: هالمرحلة أولاً.

**أخدتها أنا (صحّحني):**
1. **حقول المشروع جدول تعريفات عام** (كل الحقول لكل المشاريع، متل OpenProject `is_for_all`)، مش حقول لكل نوع مشروع.
2. **`settings.manage` لتعريف حقول المشروع** بدل مفتاح جديد؛ والمفتاح الجديد الوحيد `versions.manage`.
3. **حالة السير منفصلة عن حالة المشروع** (متل OpenProject تماماً)، بدون سير عمل ولا موافقة.
4. **أرشفة الأب مرفوضة إذا أبناؤه نشطين** (بعكس OpenProject اللي بيأرشفهم معه)، متل قاعدة أرشفة العمل عندنا (05 R3)، حتى ما يتأرشف شي بصمت.
5. **مرفقات العمل جدول جديد** بدل ما نعلّقها على تعليق، وحذفها ناعم. الفيديو مسموح بالتنزيل والتشغيل، بس **قبوله بالرفع حسب الإعدادات** (لازم المدير يضيف `mp4` للامتدادات؛ النقل رح يضيف الامتدادات المستعملة بـ OpenProject).
6. **الصور المضمّنة بالوصف أو التعليق** (روابط `/api/v3/attachments/...` بـ OpenProject) مش ضمن هالجزء؛ جزء النقل بيحوّلها لروابط للمرفق بـ IPM.
7. **المتابعون** بيوصلهم إشعار لتغيّر الحالة وللتعليق بس (مش لكل حقل)، حتى ما تكتر الإشعارات. والكاتب بيتابع تلقائياً.
8. **نسبة الإنجاز بوضعين** (`manual` / `status`) على مستوى النظام، و OpenProject عندكم على `status`، فالنقل رح يحطه `status` مع نسب الحالات (0، 10، 20، 40، 70، 80، 90، 70، 100، 0، 0).
9. **الساعات أعمدة أصلية** بالعمل (مش حقل مخصص)، حتى تنجمع بالأب وتتفلتر وتنفرز.
10. **الإصدار لمشروع واحد** بدون مشاركة بين المشاريع (البيانات كلها بدون مشاركة).

## 9. الواجهة (`ipm-web`، ضمن نفس الجزء)

- **المشروع:** حقل «المشروع الأب» بنموذج الإنشاء والتعديل؛ بالقائمة شجرة (الأبناء تحت الأب، مع طي)؛ بصفحة المشروع مسار الأب وقائمة الأبناء.
- **حقول المشروع:** بطاقة «معلومات المشروع» بصفحة المشروع مقسّمة بالأقسام، بتعديل مباشر؛ وشاشة بالإدارة لتعريف الأقسام والحقول.
- **حالة السير:** شارة ملوّنة بالقائمة وبصفحة المشروع، مع الشرح ومين عدّل.
- **العمل:** تبويب «المرفقات» (اللي كان مخفي) برفع بالسحب والإفلات، معاينة صور، تشغيل فيديو، حذف؛ وبالتفاصيل: المسؤول، الإصدار، الساعات والمتبقي، شريط نسبة الإنجاز (للقراءة بوضع `status`)، المجاميع للأب، وزر «تابِع» مع عدد المتابعين.
- **الإصدارات:** تبويب بصفحة المشروع (قائمة بتقدّم كل إصدار، إنشاء وتعديل)، وفلتر الإصدار بقائمة الأعمال.
- **الإعدادات:** وضع نسبة الإنجاز، ونسبة كل حالة بشاشة الحالات.

## 10. مش ضمن الجزء

تسجيل الوقت، سجل التغييرات الكامل، التفاعلات، المجموعات، تعدد الأدوار، سير عمل حسب الدور (المرحلة 2)؛ الاجتماعات، المستندات، اللوحات
والفلاتر المحفوظة، الإشعارات القديمة (المرحلة 3)؛ مشاركة الإصدارات بين المشاريع؛ مرفقات على المشروع نفسه؛ وأداة النقل وكلمات سر bcrypt
(جزء النقل).

## 11. تعديلات أثناء التنفيذ

الفروقات بين المواصفة المعتمدة وما انبنى، وسببها:

1. **المسؤول والإصدار والساعات والنسبة برابط منفصل** `PUT /work-items/{id}/planning` (If-Match، القيم كاملة) بدل إضافتها لـ `PUT /work-items/{id}`. السبب: رابط التعديل العادي بياخد العمل كامل، فالعميل القديم (أو أي عميل ما بيرسل الحقول الجديدة) كان رح يمسحها بدون قصد. `POST /work-items` بيقبلها اختيارياً عند الإنشاء.
2. **الإعدادات بـ `PATCH /settings`** (الموجود من الجزء 09، تعديل جزئي) بمفتاح جديد `progressMode`، مش `PUT`.
3. **نسبة الحالة** بـ `progressPercent` بإنشاء الحالة وتعديلها؛ `null` بالتعديل بيشيلها.
4. **المتابعة والمتابعون والمرفقات بدون If-Match**: المتابعة ما إلها ETag (ما بتغيّر ETag العمل، R11)، والمرفق ما بيتعدّل؛ الحذف ناعم.
5. **حدث جديد `CommentAdded`** بيرفعه كل تعليق جديد، ومعالج الإشعارات بيبعث `work-item.commented` للمتابعين الأعضاء النشطين ما عدا الكاتب والمشار إليهم.
6. **التدقيق:** قواعد جديدة بالمفردات (`workItemAttachment.created/deleted/downloaded`، `workItem.accountable`، `version.*`، `project-field*`)، والتنزيل بيتسجّل بجدول افتراضي `work.work_item_attachment_downloads` متل 05d.
7. **صلاحية `versions.manage`** بتنضاف لدور «مدير مشروع» المبني بالبذرة، ولمرة وحدة بالـ migration على القواعد القائمة (وبتنشال منها بالتراجع لأن قيد الصلاحيات القديم ما بيعرفها).
8. **الفيديو مع Range:** خدمة التخزين بترجع stream ما بيقبل seek، فالفيديو بينسخ لملف مؤقت بينمسح مع نهاية الرد، وبعدين بيرجع بـ `enableRangeProcessing` (206). باقي الأنواع stream مباشر.
9. **أنواع ملفات إضافية معروفة** (`mp4 webm doc xls ppt rar 7z`) بجدول الأنواع، بس القبول بالرفع بيضل حسب `attachmentExtensions` بالإعدادات.
10. **السيناريو 15 (migration على نسخة الإنتاج)** بيتجرّب ضمن جزء النقل قبل التطبيق على الإنتاج.

**نتيجة الاختبارات عند التسليم:** domain 257، architecture 15، integration 417 (منها 13 لهالجزء)، كلها ناجحة.

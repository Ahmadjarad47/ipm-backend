# الجزء 16: مطابقة OpenProject — المرحلة 3

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (2026-12-20) (صاحب المشروع طلب «ابدأ المرحلة 3» 2026-12-20، وموافقته المسبقة على كل المراحل وبدون أسئلة قائمة؛ القرارات بالقسم 8).
> بيعتمد على: 14، 15 (المرحلتين 1 و2 والنقل)، 04، 05، 05d، 08، 09 — كلها مُسلَّمة.

## 1. الهدف

آخر ما بقي بـ OpenProject وما إله مكان بـ IPM، بعد مسح كل الجداول المليانة (77 جدول) ومقارنتها بالمنقول:

| # | الميزة | بـ OpenProject |
|---|---|---|
| 16.1 | **الاجتماعات**: موعد ومكان ومدة، مدعوون وحضور، جدول أعمال (بنود مع ملاحظات ومدة ومقدّم وعمل مربوط ونتيجة)، إغلاق | اجتماع واحد بمشروع RADPA102B، 5 مدعوين، بند مربوط بعمل، متابع واحد |
| 16.2 | **المستندات**: مستندات المشروع بنوع ونص ومرفقات، وأنواع مستندات | مستند واحد + 6 أنواع (Note افتراضي، Idea، Proposal، Specification، Report، Documentation) |
| 16.3 | **العروض المحفوظة على الخادم** (خاصة أو عامة، لمشروع أو للكل) بدل حفظها بالمتصفح | استعلامان مسمّيان («All open» عام لمستخدم، و«New manually sorted query» بمشروع) |
| 16.4 | **المشاريع المفضّلة** (نجمة) | مفضّلة واحدة |
| 16.5 | **حقل مشروع من نوع مستخدم بيعطي دوراً**: اللي بينختار بالحقل بيصير عضواً بهالدور | «Project Manager» ← Project admin، «Project Sponsor» ← Stakeholder |
| 16.6 | **إشعارات للمسؤول (accountable)** متل المكلّف، ونقل **الإشعارات القديمة** | 1461 إشعار (610 للمسؤول، 560 للمكلّف، 154 للمتابع، 137 إشارة)، مع المقروء وغير المقروء |
| 16.7 | **أيام العمل** بالإعدادات و**مدة العمل** بأيام العمل | الجمعة والسبت عطلة |
| 16.8 | تصحيح نقل: **أنواع العمل المسموحة لكل مشروع** | المرحلة 1 قرأت الجدول القديم `projects_types` (12 مشروع)؛ الصحيح `project_types` (24 مشروع) |
| 16.9 | **المحذوفات بسجل OpenProject** بسجل المشروع | عمل محذوف («car trunk design»)، ومشروع محذوف («عربة-3») |

## 2. الجداول

| الجدول | الأعمدة | القيود |
|---|---|---|
| `work.meetings` (جديد) | `id`، `project_id`، `title varchar(200)`، `location varchar(200)`، `starts_at timestamptz`، `duration_minutes int`، `state varchar(16)` (`open` `closed`)، `author_id`، `watcher_ids uuid[] default '{}'` + الأختام + `xmin` | CHECK `duration_minutes between 1 and 1440`؛ CHECK `state`؛ FK المشروع (`RESTRICT`)؛ فهرس `(project_id, starts_at)` |
| `work.meeting_participants` (جديد) | `id`، `meeting_id`، `user_id`، `invited bool`، `attended bool null` | `(meeting_id, user_id)` فريد؛ FK `CASCADE` للاجتماع |
| `work.meeting_agenda_items` (جديد) | `id`، `meeting_id`، `title varchar(300)`، `notes text` (≤ 50000)، `duration_minutes int null`، `presenter_id uuid null`، `work_item_id uuid null`، `position int`، `in_backlog bool`، `outcome text` (≤ 50000) | FK `CASCADE` للاجتماع، `SET NULL` للعمل؛ CHECK `duration_minutes between 1 and 1440`؛ بند لازم يكون إله عنوان أو عمل |
| `config.document_types` (جديد) | `id`، `name`، `normalized_name`، `sort_order`، `is_active`، `is_default` + الأختام + `xmin` | متل `config.time_activities`: الاسم فريد، افتراضي واحد |
| `projects.documents` (جديد) | `id`، `project_id`، `type_id null`، `title varchar(200)`، `body text` (≤ 50000)، `author_id`، `deleted_at`، `deleted_by` + الأختام + `xmin` | FK المشروع والنوع؛ فهرس `(project_id) where deleted_at is null` |
| `projects.document_attachments` (جديد) | نفس أعمدة `work.work_item_attachments` مع `document_id` بدل `work_item_id` | FK `CASCADE` للمستند |
| `work.saved_views` (جديد) | `id`، `owner_id`، `project_id null`، `name varchar(120)`، `is_public bool`، `state jsonb` (≤ 16 KB) + الأختام + `xmin` | فهرس `(owner_id)`، `(project_id) where is_public` |
| `projects.project_favorites` (جديد) | `user_id`، `project_id`، `created_at` | مفتاح `(user_id, project_id)`؛ FK `CASCADE` للاثنين |
| `config.project_fields` (تعديل) | + `grants_role_id uuid null` | FK للأدوار؛ مسموح بس مع النوع `user` |
| `config.system_settings` (تعديل) | + `working_days int[] not null default '{1,2,3,4,7}'` | أيام ISO (1 الإثنين … 7 الأحد)؛ يوم واحد على الأقل، بدون تكرار |

## 3. الصلاحيات

خمس مفاتيح جديدة (مشروع)، بمجموعة جديدة «الاجتماعات والمستندات» إلا `views.publish` بمجموعة الأعمال (المجموع 57 مفتاح، 14 مجموعة):

| المفتاح | بيفتح | معه بالبذرة |
|---|---|---|
| `meetings.view` | رؤية اجتماعات المشروع (والمدعو بيشوف اجتماعه دايماً) | مدير مشروع، عضو فريق، معتمد، قارئ |
| `meetings.manage` | إنشاء وتعديل وإغلاق وحذف، والمدعوون وجدول الأعمال | مدير مشروع، عضو فريق |
| `documents.view` | رؤية المستندات وتنزيل مرفقاتها | مدير مشروع، عضو فريق، معتمد، قارئ |
| `documents.manage` | إنشاء وتعديل وحذف المستندات ومرفقاتها | مدير مشروع، عضو فريق |
| `views.publish` | حفظ عرض **عام** (للكل بالمشروع، أو للكل إذا على مستوى النظام) | مدير مشروع |

أنواع المستندات: القراءة لأي مسجّل، الكتابة `settings.manage`. المفضّلة: أي مستخدم يشوف المشروع. العرض الخاص: صاحبه فقط.

## 4. قواعد العمل

| # | القاعدة | الخطأ |
|---|---|---|
| R1 | **الاجتماع:** المشروع مرئي وغير مؤرشف؛ العنوان مطلوب ≤ 200؛ المدة 1–1440 دقيقة؛ الكتابة `meetings.manage` | 400 `Meeting.Invalid`، 403، 404 |
| R2 | **المدعوون:** كل مدعو عضو بالمشروع (أو مدير نظام)؛ بدون تكرار. المدعو الجديد بيوصله إشعار `meeting.invited` | 422 `Meeting.ParticipantsInvalid` |
| R3 | **رؤية الاجتماع:** `meetings.view` بالمشروع، أو المستخدم مدعو | 404 |
| R4 | **جدول الأعمال:** بند إله عنوان أو عمل مربوط (أو الاثنين)؛ العمل من نفس المشروع ومرئي؛ المقدّم مدعو أو عضو؛ الترتيب بقائمة المعرّفات كاملة | 400، 422 `Meeting.AgendaInvalid` |
| R5 | **الإغلاق:** اجتماع مغلق ما بيتغيّر فيه إلا النتيجة (`outcome`) والحضور، وبيرجع يتفتح بـ `reopen` | 422 `Meeting.Closed` |
| R6 | **المستند:** العنوان مطلوب ≤ 200، النص ≤ 50000، النوع مفعّل أو فاضي (بيصير الافتراضي)؛ الكتابة `documents.manage`، والحذف ناعم | 400 `Document.Invalid`، 403، 404 |
| R7 | **مرفقات المستند:** نفس قواعد مرفقات العمل (05d/14: الحجم والامتدادات من الإعدادات، تخزين S3، رابط موقّع) مع `documents.manage` للرفع والحذف و`documents.view` للتنزيل | 400، 413، 415 |
| R8 | **نوع المستند:** متل نوع النشاط (15 R5): فريد، بيتعطّل وما بينحذف، افتراضي واحد | 409، 422 |
| R9 | **العرض المحفوظ:** الاسم مطلوب ≤ 120؛ `state` JSON ≤ 16 KB (الواجهة بتحدد محتواه)؛ الخاص لصاحبه فقط؛ العام لمشروع بيحتاج `views.publish` بالمشروع، والعام للكل بيحتاجها على مستوى النظام؛ التعديل والحذف لصاحبه، أو لمن معه `views.publish` إذا عام | 400 `SavedView.Invalid`، 403، 404 |
| R10 | **المفضّلة:** المشروع مرئي؛ الإضافة مرتين نجاح؛ `GET /projects` بيرجع `isFavorite` وبيقبل `favorite=true` | 404 |
| R11 | **حقل بيعطي دوراً:** `grantsRoleId` بس لحقل نوعه `user`، والدور نطاقه `project` وضمن سقف الصلاحيات. لما تنحفظ قيم حقول المشروع، كل مستخدم مختار بالحقل: إذا مو عضو بينضاف عضو بهالدور، وإذا عضو بدور تاني بينضاف الدور كإضافي. شيل المستخدم من الحقل ما بيشيل عضويته (بتنشال يدوياً) | 422 `ProjectField.Invalid` |
| R12 | **إشعارات المسؤول:** تعيين مسؤول بيبعتله `work-item.accountable`؛ والمسؤول بيوصله متل المكلّف تغيير الحالة والتعليق (مرة وحدة مهما تعددت أسبابه)؛ والفاعل ما بيوصله إشعار عن فعله | — |
| R13 | **أيام العمل:** يوم واحد على الأقل من 1 لـ 7 بدون تكرار؛ العمل بيرجع `durationDays` = عدد أيام العمل بين البداية والاستحقاق (شاملين)، أو null إذا وحدة منهم فاضية | 400 `Settings.Invalid` |

## 5. الروابط (`/api/v1`)

| الرابط | الصلاحية | الطلب ← الرد |
|---|---|---|
| `GET /meetings?projectId&state&from&to&page&pageSize` | R3 | ترقيم ← `[{ id, projectId, projectCode, title, location, startsAt, durationMinutes, state, authorId, authorName, participantCount, agendaCount, isInvited, version }]` (الأقرب أولاً) |
| `GET /meetings/{id}` | R3 | + `participants: [{ userId, userName, invited, attended }]`، `agenda: [{ id, title, notes, durationMinutes, presenterId, presenterName, workItemId, workItemRef, workItemTitle, position, inBacklog, outcome }]`، `watcherIds` |
| `POST /projects/{id}/meetings` | `meetings.manage` | `{ title, location?, startsAt, durationMinutes, participantIds? }` ← 201 + ETag |
| `PUT /meetings/{id}` | `meetings.manage` | `{ title, location?, startsAt, durationMinutes }` (If-Match) |
| `PUT /meetings/{id}/participants` | `meetings.manage` | `{ participants: [{ userId, invited, attended? }] }` القائمة كاملة (If-Match) |
| `POST /meetings/{id}/close` / `POST /meetings/{id}/reopen` | `meetings.manage` | (If-Match) ← الاجتماع |
| `DELETE /meetings/{id}` | `meetings.manage` | 204 (If-Match) |
| `POST /meetings/{id}/agenda-items` | `meetings.manage` | `{ title?, notes?, durationMinutes?, presenterId?, workItemId?, inBacklog? }` (If-Match على الاجتماع) ← الاجتماع |
| `PUT /meetings/{id}/agenda-items/{itemId}` | `meetings.manage` | نفس الحقول + `outcome?` (If-Match) ← الاجتماع |
| `DELETE /meetings/{id}/agenda-items/{itemId}` | `meetings.manage` | (If-Match) ← الاجتماع |
| `PUT /meetings/{id}/agenda-items/order` | `meetings.manage` | `{ ids: [...] }` (If-Match) ← الاجتماع |
| `GET /document-types` | مسجّل | ← `[{ id, name, sortOrder, active, isDefault, version }]` |
| `POST /document-types` / `PUT /document-types/{id}` | `settings.manage` | `{ name, sortOrder, active, isDefault }` (If-Match بالتعديل) |
| `GET /projects/{id}/documents` | `documents.view` | ← `[{ id, projectId, title, typeId, typeName, authorId, authorName, createdAt, updatedAt, attachmentCount, version }]` |
| `GET /documents/{id}` | `documents.view` | + `body`، `attachments: [{ id, fileName, contentType, sizeBytes, uploadedBy, uploadedByName, createdAt }]` |
| `POST /projects/{id}/documents` | `documents.manage` | `{ title, typeId?, body? }` ← 201 + ETag |
| `PUT /documents/{id}` / `DELETE /documents/{id}` | `documents.manage` | (If-Match) |
| `POST /documents/{id}/attachments` | `documents.manage` | multipart `files` ← `[المرفقات]` |
| `GET /documents/{id}/attachments/{attachmentId}` | `documents.view` | ← رابط موقّع متل مرفقات العمل |
| `DELETE /documents/{id}/attachments/{attachmentId}` | `documents.manage` | 204 |
| `GET /views?projectId` | مسجّل | ← عروضي الخاصة + العامة بالمشروع (والعامة للكل): `[{ id, name, projectId, isPublic, ownerId, ownerName, isMine, canEdit, state, version }]` |
| `POST /views` | R9 | `{ name, projectId?, isPublic, state }` ← 201 + ETag |
| `PUT /views/{id}` / `DELETE /views/{id}` | R9 | (If-Match) |
| `PUT /projects/{id}/favorite` / `DELETE /projects/{id}/favorite` | رؤية المشروع | 204 |
| `GET /projects` و`GET /projects/{id}` (تعديل) | | + `isFavorite`؛ فلتر `favorite=true` |
| `GET/POST/PUT /project-fields` (تعديل) | | + `grantsRoleId` |
| `GET/PATCH /settings` (تعديل) | | + `workingDays: [1,2,3,4,7]` |
| `GET /work-items/{id}` والقوائم (تعديل) | | + `durationDays` |
| الإشعارات (تعديل) | | أنواع جديدة: `work-item.accountable`، `work-item.watched` (مستوردة)، `meeting.invited` |

## 6. البيانات الأولية

- **دايماً:** الصلاحيات الجديدة للأدوار المبنية (migration لمرة وحدة + البذرة)؛ أنواع المستندات الستة بأسماء OpenProject (Note افتراضي) إذا الجدول فاضي؛ `working_days` الافتراضي `{1,2,3,4,7}`.
- **بالتطوير:** اجتماع ومستند على بيانات العرض.

## 7. سيناريوهات القبول

1. اجتماع (R1–R3): مدير مشروع بينشئ اجتماعاً بمدعوَّين ← 201 وإشعار `meeting.invited` لكل مدعو؛ مدة 0 ← 400؛ مدعو مو عضو ← 422؛ عضو بدون `meetings.view` بس مدعو بيشوفه، وغير المدعو ← 404.
2. جدول الأعمال (R4، R5): بند بعمل من مشروع تاني ← 422؛ ترتيب بالقائمة الكاملة؛ إغلاق ← تعديل العنوان 422 والنتيجة مسموحة؛ إعادة فتح.
3. مستند (R6، R7): إنشاء بدون نوع بياخد الافتراضي؛ رفع مرفق وتنزيله؛ قارئ ما بيقدر يعدّل ← 403؛ حذف ناعم بيخفيه من القائمة.
4. أنواع المستندات (R8): اسم مكرر ← 409؛ افتراضي جديد بيلغي القديم.
5. العروض (R9): عضو بيحفظ عرض خاص ما بيشوفه غيره؛ عام بدون `views.publish` ← 403؛ مدير المشروع بيحفظ عام ← أعضاء المشروع بيشوفوه و`canEdit` إلهم false.
6. المفضّلة (R10): إضافة مرتين ← 204؛ `favorite=true` بيرجع المشروع بس؛ مشروع مو مرئي ← 404.
7. حقل بيعطي دوراً (R11): حقل مستخدم مع `grantsRoleId` ← حفظ قيمته لمستخدم مو عضو بيضيفه عضو بالدور؛ لعضو بدور تاني بيضيف الدور إضافي؛ `grantsRoleId` لحقل نصي ← 422.
8. المسؤول (R12): تعيين مسؤول ← إشعار `work-item.accountable`؛ تغيير الحالة ← المسؤول بيوصله إشعار واحد.
9. أيام العمل (R13): `workingDays: []` ← 400؛ عمل من الأحد للخميس ← `durationDays` = 5.
10. If-Match على الكتابات الجديدة (412/428)، و`dotnet test` ناجح، و`docs/http/16-openproject-parity-3.http`.

## 8. قرارات

**من صاحب المشروع:** نقل كل OpenProject وبناء كل ناقص (2026-12-19)، «ابدأ المرحلة 3» (2026-12-20)، موافقة مسبقة على كل شي وبدون أسئلة.

**أخدتها أنا (صحّحني):**
1. **ما في لوحات (boards) ولا لوحات مشروع مخصّصة للنقل:** اللوحات الخمس والودجات المخصّصة كلها بمشروعين تجريبيين انحذفوا من OpenProject؛ لوحات المشاريع الحية (16) وصفحات «My page» (25) كلها الافتراضية. لوحة الكانبان بالحالة موجودة أصلاً بـ IPM.
2. **إعدادات الإشعارات لكل مستخدم ما انبنت:** الـ 31 مستخدم عندهم نفس الإعداد الافتراضي (متابَع، إشارة، مكلّف، مسؤول)، وهو نفس سلوك IPM بعد R12. تنبيهات التواريخ ما انبعت منها ولا وحدة بـ OpenProject.
3. **العروض بالخادم بدل المتصفح:** الواجهة بترفع العروض المحفوظة محلياً مرة وحدة للخادم كعروض خاصة، وبعدها بتقرا من الخادم.
4. **الاجتماع المكرر وقوالب الاجتماعات** مش ضمن الجزء (ما في ولا واحد بـ OpenProject).
5. **أنواع العمل لكل مشروع** بتتصحح بالنقل بس للمشاريع اللي قائمتها ما تغيّرت من وقت المرحلة 1.
6. **الإشعارات القديمة** بتنضاف بعنوان وجسم عربي مبني من سبب الإشعار والعمل وفاعل التغيير، وبحالة القراءة نفسها؛ ما بتنبعت على Telegram ولا لحظياً.
7. **المحذوفات:** العمل المحذوف بيظهر سطر بسجل OpenProject لمشروعه؛ المشروع المحذوف («عربة-3») بيظهر بسجل مشروعه الأب إذا موجود، وإلا بالملاحظات.

## 9. مش ضمن الجزء

صور الملفات الشخصية (IPM ما بيعرض صور، قرار تصميم سابق)، لغة الواجهة لكل مستخدم (IPM عربي) وترتيب التعليقات المفضّل، إعدادات أمان OpenProject (IPM إله سياسته)، الجلسات والتوكنات وتطبيقات OAuth ومهام الخلفية، الاستعلامات الداخلية المؤقتة (63)، الحقل «Engineering Discipline» غير المستعمل ونص مساعدته، تعريفات مراحل المشروع الافتراضية غير المستعملة، الويكي (فاضي)، الأخبار والمنتديات والميزانيات (فاضية).

## 11. تعديلات أثناء التنفيذ

**الخلفية (2026-12-20)** — الـ migration اسمها `OpenProjectParity3`. ما تغيّر اسم أي رابط أو حقل من القسم 5؛ هاي التفاصيل اللي انحسمت أثناء التنفيذ:

1. **تنزيل مرفق المستند** (`GET /documents/{id}/attachments/{attachmentId}`) بيرجّع **الملف نفسه** متل مرفقات العمل بالضبط (مش JSON برابط): `nosniff`، و`?inline=true` للصور والفيديو، والفيديو مع Range، وكل تنزيل بينسجّل بالتدقيق (`documentAttachment.downloaded`). 404 `Attachment.NotFound`.
2. **ترتيب `GET /meetings`** («الأقرب أولاً»): القادمة من الأقرب، بعدها الماضية من الأحدث. `from`/`to` أيام تقويم (`yyyy-MM-dd`، شاملين) بتوقيت المؤسسة (`timeZone` بالإعدادات) على `startsAt`، و`state` = `open` أو `closed` (غيرها 400 `Request.InvalidEnum`).
3. **`work.meetings.revision int`** عمود زيادة (متل `members_revision` بالمشاريع): كل تغيير بالمدعوين أو جدول الأعمال بيحرّك ETag الاجتماع. بنود الجدول والمدعوون بدون أختام إنشاء (متل الجدول بالقسم 2).
4. **R3:** المدعو (أي سطر بـ `participants`، مدعو أو حاضر) بيشوف الاجتماع بشرط يشوف المشروع نفسه (`projects.view`). بنود الجدول بترجع `workItemRef`/`workItemTitle` = null لمن ما معه `tasks.view` بالمشروع.
5. **R2:** المدعو عضو بالمشروع أو معه `projects.view` على مستوى النظام. بـ `PUT /participants` بينفحص الجدد بس (اللي موجود قبل بيضل ولو طلع من المشروع). المدعوون الجدد بس بيوصلهم `meeting.invited` (الرابط `/meetings/{id}`، والنص العنوان مع الموعد بتوقيت المؤسسة). حذف الاجتماع فعلي (مع مدعويه وجدوله) ومسموح ولو مغلق.
6. **R4/R5:** شكل البند (عنوان > 300، نص > 50000، مدة خارج 1–1440) ← 400 `Meeting.Invalid`؛ بند بدون عنوان ولا عمل، عمل من مشروع تاني، مقدّم مو مدعو ولا عضو، ترتيب ناقص أو مكرر ← 422 `Meeting.AgendaInvalid`. بالاجتماع المغلق: `PUT` البند لازم يبعت نفس الحقول (بس `outcome` بيتغيّر)، و`PUT /participants` نفس الأشخاص ونفس `invited` (بس `attended`)، وإلا 422 `Meeting.Closed`. `inBacklog` الفاضي بالتعديل بيحافظ على القيمة.
7. **R8:** اسم فاضي أو أطول من 60 ← 400 `DocumentType.Invalid`؛ افتراضي غير مفعّل ← 422 `DocumentType.DefaultInactive`؛ اسم مكرر ← 409 `DocumentType.NameTaken`.
8. **R6:** نوع غير موجود أو معطّل ← 400 `Document.Invalid`؛ النوع الحالي للمستند بيضل مسموح ولو تعطّل. المشروع المؤرشف ← 422 `Project.Archived` لكل كتابة (اجتماعات ومستندات ومرفقات). استجابة المرفق فيها `sizeBytes` (متل القسم 5؛ مرفقات العمل اسمها `size`). جدول `document_attachments` فيه `description` متل مرفقات العمل (فاضي دايماً).
9. **R9:** `GET /views` بيرجّع كل عروضي الخاصة (مهما كان `projectId`، والواجهة بتحفظها عادة بدون مشروع) والعروض العامة للكل؛ ومع `projectId=X` كمان العروض العامة لـ X، والمشروع المخفي ← 404. عروضي العامة لمشاريع تانية ما بتطلع إلا بمشروعها. التعديل: جعل العرض عاماً أو نقله لمشروع تاني بيحتاج `views.publish` بالمكان الجديد؛ صاحب العرض بيضل يعدّله. الرفض ← 403 `Auth.Forbidden` وبينسجّل بالأحداث الأمنية.
10. **R11:** بالتعديل `PUT /project-fields/{id}` بدون `grantsRoleId` بيشيل الدور (PUT كامل). عند حفظ القيم: المستخدم غير النشط بينتخطّى، وإعطاء الدور بيحتاج الحافظ يملك كل صلاحياته بالمشروع (403 `Role.PermissionNotGrantable`، متل إدارة الأعضاء)، وبيسري كمان على إنشاء مشروع مع `fields`. أي عضوية جديدة بتبطل طلبات موافقة «الأعضاء» المعلّقة وبتمسح ذاكرة الصلاحيات للمعنيين.
11. **R12:** المسؤول بينضاف لمستلمي تغيير الحالة (مع المكلّفين والمتابعين) ولمستلمي التعليق (مع المتابعين، لأن IPM ما بيبعت تعليقات للمكلّفين أصلاً)، مرة وحدة.
12. **R13:** `workingDays` غلط ← 400 بالكود `Validation.Failed` ومسار الحقل `workingDays` (متل باقي مفاتيح `PATCH /settings`)، مش `Settings.Invalid`. القيم بتنحفظ مرتبة. `durationDays` بيطلع بكل ردود العمل (القراءة والقوائم و«مهامي» والروابط وردود الأوامر).
13. **البذرة:** أنواع المستندات الستة كمان بالبذرة الدائمة (إذا الجدول فاضي) لقواعد البيانات اللي ما انعملت بالـ migrations (الاختبارات). بالتطوير: اجتماع ببندين ومستند على مشروع أول تعليق تجريبي.
14. **النقل (16.6، 16.8، 16.9)** شغل أداة النقل (`tools/`) ومش ضمن هالتعديل؛ الخلفية عرّفت بس النوع `work-item.watched` للإشعارات المستوردة.

# الجزء 13: الهيكلية (شجرة فولدرات وملفات لكل قسم) — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **معتمدة من صاحب المشروع (2026-12-07)**، منفَّذة (التعديلات عند التنفيذ بالبند 11).
> يعتمد على: [الجزء 01](01-identity.md) (الصلاحيات والأدوار)، [الجزء 08](08-activity-audit-notifications.md) (سجل التدقيق)، [الجزء 12](12-departments.md) (الأقسام وقاعدة العرض R14). كلها مُسلَّمة.
> المرجع: ملف `Project Template.zip` من صاحب المشروع (فولدرات فاضية: Circuit Design، Firmware/…/{Build، Source Code}، Manuals، Memory Structure، Refrences، Release Documentation، Software Utility، Fabrication Requirments).

## 1. الهدف
كل قسم إله **«الهيكلية»**: شجرة فولدرات وحدة خاصة فيه، بتشتغل كأرشيف ملفات القسم (مستندات، مخططات، برامج وملفات firmware). مدير الهيكلية بيضيف ويسمّي ويحذف الفولدرات، أو بيستورد الشجرة كاملة من ملف zip متل القالب المرفق؛ وأعضاء القسم بيرفعوا ملفات جوّا الفولدرات وبينزّلوها. الملفات نفسها **مش بقاعدة البيانات**: بتنحفظ بخدمة **MinIO (متوافقة مع S3)** الموجودة على السيرفر، والتنزيل بيصير عن طريق **رابط مؤقت** من MinIO.

الهيكلية **مش مربوطة بالمشاريع**: ما بتنسخ لكل مشروع.

**مش ضمن هالجزء:** انظر §10.

## 2. الجداول
schema الموجود: **`org`**.

**`org.department_folders`** (كيان مدقَّق `AuditableEntity`):
| العمود | ملاحظات |
|---|---|
| `id` (uuid v7) | |
| `department_id` | FK → `org.departments` (Restrict) |
| `parent_id?` | FK → `org.department_folders` (Restrict)؛ فاضي = فولدر جذر. الأب بنفس القسم دائماً |
| `name` (1–120) · `normalized_name` (≤120) | الاسم المطبَّع (trim + أحرف صغيرة) **فريد بين الإخوة** |
| `deleted_at?` · `deleted_by?` | حذف ناعم |
| الأعمدة المدقَّقة | `created_at`، `created_by`، `updated_at`، `updated_by`، `xmin` (النسخة) |
| الفهارس | فريد جزئي `(department_id, parent_id, normalized_name) WHERE deleted_at IS NULL` بـ `NULLS NOT DISTINCT` (حتى الجذور كمان ما تتكرر)؛ `(department_id)`؛ `(parent_id)` |

**`org.department_files`** (كيان مدقَّق، ما بيتعدّل بعد الإنشاء إلا الحذف):
| العمود | ملاحظات |
|---|---|
| `id` (uuid v7) · `folder_id` · `department_id` | `department_id` منسوخ من الفولدر (للصلاحيات والفهرسة) |
| `file_name` (1–255) | الاسم الأصلي بعد التنظيف (R9)، **للعرض فقط** |
| `content_type` (≤150) · `size_bytes` (> 0) · `sha256` (64 hex) | |
| `storage_key` (فريد) | `departments/{departmentId}/{fileId}`: **بدون** الاسم الأصلي ولا الامتداد |
| `uploaded_by` · `created_at` | |
| `deleted_at?` · `deleted_by?` | حذف ناعم |
| الفهارس | `(folder_id) WHERE deleted_at IS NULL`؛ `(department_id)` |

- **المحتوى بـ MinIO** ببكت واحد من الإعداد `FileStorage:Bucket`. ما في نسخة على قرص الـ API.

## 3. الصلاحيات
مجموعة جديدة `structure` («الهيكلية»)، مفتاحين بنطاق النظام (من 46 إلى **48**):
| المفتاح | المعنى | معه بالبذرة |
|---|---|---|
| `structure.manage` | إضافة الفولدرات وتسميتها وحذفها، والاستيراد من zip، وحذف أي ملف، والرفع بأي قسم بيقدر يشوفه | `system_admin` |
| `structure.upload` | الرفع لفولدرات **قسمك الحالي** فقط، وحذف ملفاتك انت | `system_admin`، `staff`، `pmo` |

- **العرض والتنزيل** (الشجرة والملفات والرابط): نفس قاعدة عرض القسم بالجزء 12 R14 (`DepartmentAccess`): `departments.view_all`، أو `departments.view` وانت عضو حالي بالقسم، أو `departments.manage`. ما في مفتاح جديد للتنزيل.
- مفاتيح `files.*` الموجودة ما إلها دخل هون (هي بنطاق المشروع).

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | **الاسم:** بعد الـ trim من 1 لـ 120 حرف، بدون `/` `\` ولا محارف تحكم، ومش `.` ولا `..` | 400 `DepartmentFolder.InvalidName` |
| R2 | **فريد بين الإخوة** بدون حساسية لحالة الأحرف (والسباق على نفس الاسم من الفهرس ← نفس الخطأ) | 409 `DepartmentFolder.NameTaken` |
| R3 | **الأب:** موجود وغير محذوف وبنفس القسم؛ والعمق الأقصى **10** مستويات (الجذر = 1) | 404 `DepartmentFolder.NotFound` · 400 `DepartmentFolder.TooDeep` |
| R4 | **القسم المعطّل** هيكليته للقراءة والتنزيل بس: ما في إضافة ولا تعديل ولا رفع ولا حذف | 409 `Department.Inactive` |
| R5 | **حذف فولدر** بيحذف حذفاً ناعماً الفولدر وكل اللي تحته (فولدرات وملفات) بمعاملة وحدة، بـ If-Match على الفولدر نفسه. الرد بيرجّع `{ folders, files }` المحذوفة. الملفات بتضل بـ MinIO | 412 / 428 |
| R6 | **إعادة التسمية** بـ If-Match، وبتمر على R1 وR2. **النقل** (تغيير الأب) مش ضمن الجزء | 409 / 412 / 428 |
| R7 | **الرفع:** 1–10 ملفات بالطلب. كل ملف > 0 و≤ `FileStorage:MaxFileMb` (افتراضي **200**). **كل الامتدادات مسموحة** هون (برامج وfirmware: exe، hex، bin، zip…)، لأن التنزيل دائماً كمرفق (R10). قائمة `attachmentExtensions` بالإعدادات ما بتنطبق على الهيكلية | 400 `DepartmentFile.TooMany` · `DepartmentFile.Empty` · `DepartmentFile.TooLarge` (بتسمّي الملف والحد) |
| R8 | **الذرّية:** بيتحقق من **كل** الملفات قبل ما ينحفظ شي؛ بعدين بتنرفع الكائنات لـ MinIO، وبعدها السطور بمعاملة وحدة. إذا فشلت المعاملة بتنمسح الكائنات المرفوعة. يا كل شي يا ولا شي | — |
| R9 | **اسم الملف:** بيتشال منه أي مسار (`/` `\`) ومحارف التحكم، ويتقص لـ 255؛ فاضي بعد التنظيف ← `file`. **اسم مكرّر بنفس الفولدر مسموح** (كل رفع سطر جديد، والقائمة بتبيّن التاريخ والرافع) | — |
| R10 | **الرابط:** `GET /department-files/{id}/link` بيرجّع رابط MinIO موقَّع صالح **5 دقائق**، مع `response-content-disposition=attachment; filename*=UTF-8''<الاسم>` و`response-content-type=application/octet-stream`، فما في ملف بينفتح أو بيتنفّذ بالمتصفح. كل طلب رابط بينكتب بسجل التدقيق (`departmentFile.downloaded`، مع المستخدم والقسم والملف) | 403 / 404 `DepartmentFile.NotFound` |
| R11 | **حذف ملف:** صاحب `structure.manage`، أو الرافع نفسه ومعه `structure.upload` وهو لسا عضو بالقسم. حذف ناعم، والكائن بيضل بـ MinIO | 403 / 404 |
| R12 | **الاستيراد من zip:** بيقرأ **أسماء الفولدرات بس** من فهرس الملف (`System.IO.Compression`، ما في فك ولا كتابة على القرص)؛ الملفات اللي جوّا الـ zip بتنتجاهل. الفولدرات بتنضاف تحت فولدر الهدف (`parentId` اختياري، فاضي = الجذر)، و**بتندمج** مع الموجود بنفس الاسم (ما في تكرار ولا خطأ). كل اسم بيمر على R1 وR3؛ أي اسم غلط بيرفض الاستيراد كله. حد أقصى **500** فولدر و**10 MB** للملف. إذا الـ zip كله جوّا فولدر واحد (متل `Project Template/`) بيصير هو نفسه فولدر بالشجرة | 400 `DepartmentFolder.ImportInvalid` (مع السبب) |
| R13 | **القراءة:** `GET /departments/{id}/folders` بيرجّع كل فولدرات القسم غير المحذوفة **مسطّحة** (الواجهة بتبني الشجرة)، مرتّبة بالاسم، مع `fileCount` المباشر | 403 |
| R14 | **التدقيق:** `departmentFolder.created` · `departmentFolder.renamed` · `departmentFolder.deleted` · `departmentFile.uploaded` · `departmentFile.deleted` · `departmentFile.downloaded`. الحذف المتتالي بيكتب سطر لكل فولدر وملف | — |
| R15 | **التزامن:** كل كتابة بتقفل صف القسم `FOR SHARE` (`IDepartmentLocks` الموجود) حتى ما ينكتب بقسم عم يتعطّل بنفس اللحظة | — |

## 5. الروابط (`/api/v1`)
مجموعة جديدة «الهيكلية»:
| الرابط | الصلاحية | الطلب ← الرد | ملاحظات |
|---|---|---|---|
| `GET /departments/{id}/folders` | عرض القسم | ← `[{ id, parentId, name, fileCount, version }]` | R13 |
| `POST /departments/{id}/folders` | `structure.manage` | `{ parentId?, name }` ← 201 الفولدر + ETag | R1–R4 |
| `POST /departments/{id}/folders/import` | `structure.manage` | `multipart/form-data`: `file` (zip)، `parentId?` ← `{ created, existing }` | R12 |
| `PUT /department-folders/{folderId}` | `structure.manage` | If-Match · `{ name }` ← الفولدر | R6 |
| `DELETE /department-folders/{folderId}` | `structure.manage` | If-Match ← `{ folders, files }` | R5 |
| `GET /department-folders/{folderId}/files` | عرض القسم | ← `[{ id, fileName, size, contentType, uploadedBy, createdAt }]` | الأحدث أولاً |
| `POST /department-folders/{folderId}/files` | `structure.upload` (قسمك) أو `structure.manage` | `multipart/form-data`: `files` (1–10) ← 201 `[ملف]` | R7–R9. حد حجم الطلب = 10 × `MaxFileMb` على هالرابط بس |
| `GET /department-files/{fileId}/link` | عرض القسم | ← `{ url, expiresAt }` | R10 |
| `DELETE /department-files/{fileId}` | R11 | ← 204 | |

الأخطاء problem+json بالعربي:
| الرمز | الحالة | الرسالة |
|---|---|---|
| `DepartmentFolder.NotFound` | 404 | الفولدر غير موجود. |
| `DepartmentFolder.InvalidName` | 400 | اسم الفولدر غير صالح: من 1 إلى 120 حرفاً، بدون / أو \. |
| `DepartmentFolder.NameTaken` | 409 | يوجد فولدر بهذا الاسم في نفس المكان. |
| `DepartmentFolder.TooDeep` | 400 | لا يمكن تجاوز 10 مستويات من الفولدرات. |
| `DepartmentFolder.ImportInvalid` | 400 | ملف الاستيراد غير صالح: {السبب}. |
| `DepartmentFile.NotFound` | 404 | الملف غير موجود. |
| `DepartmentFile.TooMany` | 400 | يمكن رفع 10 ملفات كحد أقصى في المرة الواحدة. |
| `DepartmentFile.Empty` | 400 | الملف «{الاسم}» فارغ. |
| `DepartmentFile.TooLarge` | 400 | الملف «{الاسم}» أكبر من الحد المسموح ({n} ميغابايت). |
| `FileStorage.Unavailable` | 503 | خدمة الملفات غير متاحة حالياً. حاول لاحقاً. |

## 6. الإعدادات والبيانات الأولية
**إعدادات `FileStorage`** (appsettings / متغيرات بيئة، مش بشاشة الإعدادات):
| المفتاح | المعنى |
|---|---|
| `Endpoint` | عنوان MinIO من داخل شبكة الحاويات (متل `http://minio:9000`) |
| `PublicEndpoint` | العنوان اللي بيوصله متصفح المستخدم، وبيدخل بالروابط الموقّعة |
| `AccessKey` · `SecretKey` | مفاتيح MinIO (أسرار، ما بتنكتب بالمستودع) |
| `Bucket` | افتراضي `ipm-files`؛ بينعمل تلقائياً عند التشغيل إذا مش موجود |
| `MaxFileMb` | افتراضي 200 |

- **دائماً:** ما في فولدرات. ومفاتيح `structure.*` للأدوار المذكورة بـ §3 (`GrantMissing` بالقواعد الموجودة).
- **للتطوير فقط (`Seed:Demo`):** شجرة «Project Template» نفسها على قسم «تقنية المعلومات» التجريبي، بدون ملفات.
- **التطوير المحلي:** خدمة `minio` جديدة بـ `docker-compose.yml` مع volume `miniodata`.

## 7. سيناريوهات القبول
1. **الفولدرات (R1–R3، R6):** إنشاء جذر وفرعي؛ اسم مكرّر بين الإخوة (بحالة أحرف مختلفة) ← 409؛ نفس الاسم تحت أب تاني ← 201؛ اسم فيه `/` أو `..` ← 400؛ المستوى 11 ← 400؛ أب من قسم تاني ← 404؛ إعادة تسمية بـ ETag قديم ← 412، وبدونه ← 428.
2. **الحذف (R5):** حذف فولدر فيه فرعيين و3 ملفات ← `{ folders: 3, files: 3 }`، والقائمة ما بترجّعهم، وما بيتغيّر شي بـ MinIO؛ والاسم صار متاح من جديد.
3. **الاستيراد (R12):** `Project Template.zip` على قسم فاضي ← نفس الشجرة (20 فولدر)؛ نفس الملف مرة تانية ← `created: 0`؛ zip فيه اسم غلط ← 400 وما بينضاف شي.
4. **الرفع (R7–R9):** ملفين (`.hex` و`.exe`) ← 201 والكائنات بـ MinIO بالمفتاح `departments/{dept}/{id}`؛ 11 ملف ← 400؛ ملف فاضي ← 400؛ ملف أكبر من الحد ← 400 باسمه؛ ملف صالح مع ملف فاضي ← 400 وما في ولا سطر ولا كائن؛ اسم `../../x.bin` بينحفظ `x.bin`.
5. **الرابط (R10):** الرابط بينزّل نفس المحتوى بايت ببايت كمرفق بالاسم الأصلي؛ وبيظهر سطر `departmentFile.downloaded` بسجل التدقيق.
6. **الصلاحيات (§3، R11):** عضو بقسم تاني معه `departments.view` بس ← 403 على الشجرة والرابط؛ `staff` بيرفع لقسمه وبياخد 403 على قسم تاني؛ `staff` ما بيقدر يضيف فولدر ← 403؛ الرافع بيحذف ملفه، وما بيحذف ملف غيره ← 403؛ المدير بيحذف أي ملف.
7. **القسم المعطّل (R4):** القراءة والرابط ← 200؛ أي كتابة ← 409.
8. **MinIO واقف:** الرفع والرابط ← 503 `FileStorage.Unavailable`، وما في سطور يتيمة.
9. **التوافق:** كل اختبارات 00–12 بتضل خضراء، و`MigrationTests` ناجح، والروابط ظاهرة بـ `/docs`، و`docs/http/13-department-structure.http` فيه مثال لكل رابط.

## 8. قرارات
**منك (2026-12-07):**
- شجرة وحدة لكل قسم، مش مربوطة بالمشاريع.
- التخزين بـ MinIO / S3 الموجود على السيرفر، والملفات بتبين كروابط.
- كل أنواع الملفات مسموحة بالهيكلية (البرامج كمان)، والتنزيل دائماً كمرفق.
- المدير بيعدّل الفولدرات، والأعضاء بيرفعوا وبينزّلوا.
- الواجهة بـ Angular Material `mat-tree`.

**مني (صحّحني):**
1. **واجهة `IFileStorage`** بالـ Application وتنفيذ `S3FileStorage` بالـ Infrastructure، **منسوخين من erp101** (`Erp101.Application/Abstractions/Storage/IFileStorage.cs`)، مع `ForcePathStyle` لـ MinIO. هي نفسها اللي مسودة 05d (مرفقات التعليقات) رح تستعملها، فاللي بينفّذ أول بيضيفها.
2. **الرفع بيمر عبر الـ API** (مش رفع مباشر من المتصفح لـ MinIO)، حتى الصلاحيات والتحقق والذرّية يضلوا بمكان واحد. السعر: حمل الشبكة على الـ API للملفات الكبيرة.
3. **التنزيل برابط موقَّع من MinIO** (5 دقائق) بدل ما الـ API يمرّر المحتوى: أسرع وما بيحمّل الـ API. يعني **`PublicEndpoint` لازم يكون واصل من أجهزة المستخدمين**.
4. **«نسخ الرابط» بالواجهة** بينسخ رابط الصفحة نفسها (`/departments/{id}?tab=structure&folder={fid}`)، مش رابط MinIO، لأن الرابط الموقّع بيخلص بعد 5 دقائق وبيتجاوز الصلاحيات.
5. **حذف ناعم** للفولدرات والملفات، والكائنات بتضل بـ MinIO (ما في حذف فعلي بهالنسخة).
6. **الاستيراد من zip** للفولدرات بس، حتى القالب المرفق يبني الشجرة بكبسة.
7. **حد 200 MB للملف** من الإعدادات (مش من شاشة الإعدادات)، و10 ملفات بالطلب.
8. **مفتاحين جديدين** (`structure.manage` و`structure.upload`) بدل استعمال `departments.manage` و`files.*`، لأن `files.*` بنطاق المشروع، والرفع لازم يكون متاح للموظف العادي بقسمه.
9. **ما في فحص للمحتوى** (توقيع أو مضاد فيروسات)؛ الحماية بالتنزيل كمرفق و`octet-stream`.

## 9. نقاط ربط للأجزاء الجاية (مش ضمن هالجزء)
| الجزء | يستفيد من |
|---|---|
| 05d (مرفقات التعليقات) | `IFileStorage` و`S3FileStorage` (مشتركين) |
| لاحقاً | قالب هيكلية بينسخ لكل مشروع، نقل بالسحب، نسخ الملفات، البحث بالملفات |

## 10. مش ضمن الجزء
نقل الفولدرات أو الملفات (سحب وإفلات)، نسخ الملفات وإصداراتها، معاينة الملفات، الحذف الفعلي من MinIO وسياسة الاحتفاظ، حد مساحة لكل قسم، فحص المحتوى ومضاد الفيروسات، رفع مباشر من المتصفح لـ MinIO، رفع فولدر كامل بملفاته، ربط الهيكلية بالمشاريع، إشعارات الرفع، تغييرات `Ipm.RealTime`.

## 11. تعديلات أثناء التنفيذ
اللي اختلف عن المواصفة المعتمدة عند التنفيذ (2026-12-07):

1. **المخزن SeaweedFS مش MinIO، ومشترك مع 05d.** صورة `minio/minio` ما عادت قابلة للسحب (`repository does not exist`)، فاستعملنا نفس خدمة S3 اللي جابتها 05d بالتطوير والاختبار (SeaweedFS، الخدمة `storage` بـ `docker-compose.yml`، منفذ `127.0.0.1:8433`). ما أضفنا خدمة `minio` ولا `Testcontainers.Minio`. الكود بيشتغل مع أي S3 (MinIO على السيرفر كمان) بتغيير الإعدادات.
2. **أسماء الإعدادات:** القسم `Storage` (مش `FileStorage`) والـ bucket الافتراضي `ipm` (مش `ipm-files`)، لأن `IFileStorage` و`S3FileStorage` و`StorageOptions` تنفّذوا بجزء 05d بنفس الجلسة (المفاتيح: `Endpoint`، `AccessKey`، `SecretKey`، `Bucket`). أضفنا لهالقسم `PublicEndpoint` (العنوان اللي بيوصله المتصفح، وبيدخل بالروابط الموقّعة؛ فاضي = `Endpoint`) و`MaxFileMb` (افتراضي 200). مفاتيح الكائنات تحت `departments/` فما في تعارض مع `comments/`. و`Storage__PublicEndpoint` مضبوط بـ `docker-compose.yml` وبـ `appsettings.Development.json`.
3. **واجهة `IFileStorage`** أضفنا لها `CreateDownloadLinkAsync` (رابط موقّع مبني على `PublicEndpoint`، مع `response-content-disposition` و`response-content-type`)، وبتعمل فحص `HEAD` للكائن قبل التوقيع: المخزن واقف ← 503، والكائن ناقص (انحذف باليد) ← 404 `DepartmentFile.NotFound`. وأضفنا `FileStorageLimits` (حد حجم الملف من الإعدادات) بالـ Application.
4. **رمز 503:** الجزء يرجّع `FileStorage.Unavailable` (حسب هالمواصفة)، بينما طبقة التخزين المشتركة بترجّع `File.StorageUnavailable` (حسب 05d)؛ بتتحوّل لرمز هالجزء داخل معالجات الهيكلية. نوع الخطأ `ErrorType.Unavailable` (503) أضافته 05d.
5. **رمز إضافي:** الرفع بدون أي ملف ← 400 `DepartmentFile.NoFiles` («1–10 ملفات» ما إلها رمز بالجدول لحالة الصفر).
6. **الردود:** ملف القائمة بيرجّع كمان `folderId` و`uploadedByName` (`uploadedBy` هو المعرّف)؛ ورد الإنشاء والتسمية فيه `departmentId` و`createdAt` و`updatedAt` و`version`.
7. **الاستيراد من zip:** بيتجاهل مجلد `__MACOSX` (نفايات أرشيفات ماك)، وأي جزء فاضي بالمسار (`A//B`) أو `.`/`..` بيرفض الاستيراد كله. أسماء المدخلات بتنقرأ UTF-8. العمق بيتحقق من الأب الهدف + أعمق مسار قبل أي إضافة (400 `DepartmentFolder.TooDeep`).
8. **الصلاحيات للأدوار الموجودة:** `GrantMissing` بيعطي `system_admin` المفتاحين بكل تشغيل، أما `staff` و`pmo` الموجودين بقواعد قديمة فبياخدوا `structure.upload` **مرة وحدة** بخطوة بيانات داخل المهاجرة `DepartmentStructure` (حتى ما يرجع المفتاح بعد ما مدير يشيله)، والقواعد الجديدة بتاخده من البذرة. التراجع (`Down`) بيشيل المفتاحين من كل الأدوار قبل ما يرجّع قيد `ck_roles_permissions_known` القديم (46 مفتاح).
9. **حدث التنزيل بسجل التدقيق** بينكتب متل تصدير التدقيق: سطر مباشر بـ `audit_log` (الجدول الوهمي `org.department_file_downloads`، الإجراء `departmentFile.downloaded`، `subjectLabel` = اسم الملف) عبر `IAuditFeed.RecordFileDownloadAsync`.
10. **حجم الطلب:** حد حجم الطلب على رابط الرفع بس = `10 × MaxFileMb + 1 MB` (ببيانات `RequestSizeLimit` على الرابط)، وحد جسم multipart بالـ `FormOptions` = `10 × MaxFileMb` (الافتراضي 128 MB كان بيرفض ملف 200 MB). الرابطان multipart (الرفع والاستيراد) بـ `.DisableAntiforgery()` لأن الـ API بيستعمل Bearer.
11. **R15 والقفل:** كل كتابة (إضافة، تسمية، حذف فولدر، استيراد، رفع، حذف ملف) بتمر على `IDepartmentLocks.ForMembershipAsync` (`FOR SHARE`) وبتفحص القسم المعطّل جواته. الرفع بيخزّن الكائنات جوّا القفل، وإذا فشل أي شي بعدها (حتى فشل الـ commit) بيمسح الكائنات المرفوعة.
12. **بذرة العرض التجريبي:** معرّفات فولدرات «Project Template» بنطاق `01970000-0000-7000-8021-0000000000NN` (NN من 01 لـ 20)، وبتنخطّى إذا القسم عليه فولدرات من غير القالب.
13. **الاختبارات:** تكامل الملفات بتشتغل على SeaweedFS الحقيقي من `ApiFactory` (بدل نسخة بالذاكرة): كائنات حقيقية، رابط موقّع بيتنزّل بالبايت مع `Content-Disposition: attachment`، وملفات `S3FileStorageTests` على نفس المخزن؛ حالات المخزن الواقف والحد الصغير وفشل الرفع بنص الطريق بتستعمل مضيفاً ثانياً (`WithWebHostBuilder`) بإعدادات أو مخزن مغلّف (`FlakyFileStorage`).

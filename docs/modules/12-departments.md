# الجزء 12: إدارة الأقسام — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **معتمدة من صاحب المشروع، والباك اند منفّذ** (انظر §11).
> يعتمد على: [الجزء 01](01-identity.md) (المستخدمون والأدوار والصلاحيات)، [الجزء 05](05-work-items.md) (عناصر العمل والتكليف)، [الجزء 08](08-activity-audit-notifications.md) (سجل التدقيق)، [الجزء 09](09-dashboard-search-settings.md) (تعريف المتأخر وقاعدة المدى الزمني R9). كلها مُسلَّمة.
> المرجع (للفهم فقط): لا يوجد مرجع خارجي.

## 1. الهدف
كل موظف بيتبع قسمًا واحدًا، والمؤسسة بدّها تشوف **شو اشتغل كل قسم** (الأرشيف) و**وين واصل هلق** (اللوحة) بدون ما يضيع التاريخ لما ينتقل موظف من قسم لقسم. فبنحفظ ثلاث أشياء: القسم الحالي للمستخدم، تاريخ انتماءاته، وتاريخ تكليفاته مع **قسم المكلَّف وقت التكليف**. النقل ما بيعيد كتابة التاريخ: القسم القديم بيضل صاحب العمل اللي انكلّف فيه موظفه وقتها لحد ما يتغيّر التكليف.

**مش ضمن هالجزء:** انظر §10.

## 2. الجداول
schema جديد: **`org`**.

**`org.departments`** (كيان مدقَّق `AuditableEntity`):
| العمود | ملاحظات |
|---|---|
| `id` (uuid v7) | القسم الافتراضي بمعرّف ثابت `01970000-0000-7000-8020-000000000001` («الإدارة العامة») |
| `name` (≤100) · `normalized_name` (≤100) | الاسم المطبَّع **فريد** (بدون حساسية لحالة الأحرف) |
| `description` (≤500) | فاضي مسموح |
| `is_active` · `is_default` | فهرس فريد جزئي `WHERE is_default` (قسم افتراضي واحد)، وقيد `NOT is_default OR is_active` |
| الأعمدة المدقَّقة | `created_at`، `created_by`، `updated_at`، `updated_by`، `xmin` (النسخة) |

**`identity.users.department_id`** (`uuid NOT NULL`): القسم الحالي. FK بـ Restrict وفهرس.

**`org.department_memberships`** (تاريخ، إضافة فقط، بدون ETag ولا تدقيق):
| العمود | ملاحظات |
|---|---|
| `id` (uuid) · `user_id` · `department_id` | |
| `from_at` · `to_at?` · `changed_by?` | فهرس فريد جزئي `(user_id) WHERE to_at IS NULL` (انتماء مفتوح واحد)، وفهرس `(department_id, to_at)` و`(user_id, from_at)` |

**`work.work_item_assignments`** (تاريخ التكليف، `AuditableEntity` و`IAuditSubject`):
| العمود | ملاحظات |
|---|---|
| `id` · `work_item_id` · `project_id` | `project_id` منسوخ لأن العمل ما بيغيّر مشروعه |
| `user_id` · `department_id` | **قسم المكلَّف وقت التكليف** |
| `assigned_at` · `assigned_by?` · `unassigned_at?` · `unassigned_by?` | |
| الفهارس | فريد جزئي `(work_item_id, user_id) WHERE unassigned_at IS NULL`؛ `(department_id, work_item_id)`؛ `(department_id, work_item_id) WHERE unassigned_at IS NULL`؛ `(user_id)`؛ `(work_item_id, assigned_at)` |

**`work.work_items.completed_at`** (`timestamptz`, اختياري): تاريخ الإنجاز.

## 3. الصلاحيات
أربعة مفاتيح جديدة بمجموعة `departments` («الأقسام»)، نطاق النظام (من 42 إلى **46**):
| المفتاح | المعنى |
|---|---|
| `departments.view` | عرض قسمك وأرشيفه ولوحة قيادته (قسمك **الحالي** فقط) |
| `departments.view_all` | عرض كل الأقسام وأرشيفها ولوحات قيادتها |
| `departments.manage` | إنشاء الأقسام وتعديلها وتعطيلها (ومعها قراءة قائمة الأقسام وتفاصيلها) |
| `departments.tasks.view` | عرض أعمال القسم حتى خارج مشاريعك (توسعة اختيارية، داخل الأقسام المسموح لك تشوفها فقط) |

- الأدوار المدمجة ما بتتغيّر: `system_admin` وحده بياخد المفاتيح تلقائياً، والمدير بيمنحها لغيره عبر الأدوار.
- نقل الموظف بين الأقسام بيضل تحت `permissions.assign` متل باقي إدارة المستخدمين.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | **كل مستخدم إله قسم:** `departmentId` اختياري بالـ API (الإنشاء: فاضي ← الافتراضي؛ التعديل: فاضي ← بدون تغيير)، والواجهة بتجعله إلزامياً | 404 `Department.NotFound` |
| R2 | **الأسماء فريدة** بدون حساسية لحالة الأحرف | 409 `Department.NameTaken` |
| R3 | **الأقسام ما بتنحذف.** التعطيل مرفوض للقسم الافتراضي، ولأي قسم فيه مستخدم **فعّال** | 409 `Department.DefaultCannotBeDeactivated` · `Department.HasActiveMembers` (مع العدد) |
| R4 | **القسم المعطّل** ما بيقبل موظفين ولا تكليفات جديدة، وأرشيفه ولوحته بيضلوا مقروءين | 409 `Department.Inactive` |
| R5 | **النقل:** بيسكّر الانتماء المفتوح، وبيفتح انتماء جديد، وبيغيّر `department_id`. **المهام المفتوحة ما بتنتقل ولا بينلغى تكليفها**، وما في إشعار | — |
| R6 | **تاريخ التكليف بنقطة وحدة:** أي تغيير على `assignee_ids` (إنشاء، تعديل، جماعي، تطبيق تعديل حساس، seed) بيفتح صفوف للمضافين بقسمهم الحالي وبيسكّر صفوف المحذوفين، **بنفس المعاملة** | — |
| R7 | **القسم المختار:** الطلب ممكن يحمل `assigneeDepartments: [{userId, departmentId}]`. لكل مكلَّف **مضاف جديد** إله مدخل: لازم قسمه الحالي هو المختار وفعّال. المدخلات لازم تكون ضمن `assigneeIds`. المضاف بدون مدخل (عملاء API، الموافقات) مقبول وبينحفظ قسمه الحالي. **المكلَّف اللي ما تغيّر ما بينفحص من جديد** | 400 `WorkItem.AssigneeNotInDepartment` · `WorkItem.AssigneeDepartmentsInvalid` |
| R8 | **أرشيف القسم:** كل عمل إله أي صف تكليف (مفتوح أو مسكّر) بهالقسم، بما فيها الأعمال المؤرشفة (معلَّمة) | — |
| R9 | **لوحة القسم:** الأعمال اللي إلها صف **مفتوح** بالقسم، غير المؤرشفة، بمشروع غير مؤرشف | — |
| R10 | **تاريخ الإنجاز:** بيتعبّى عند الدخول بحالة فئتها «منجز» (ويبقى لو انتقل لحالة منجزة تانية)، وبينمسح بأي فئة تانية. الملغى ما إله تاريخ إنجاز | — |
| R11 | **الإحصائيات:** قيد الانتظار = `not-started`؛ قيد التنفيذ = `active` + `blocked`؛ منجز = `done`؛ الملغى لحاله؛ المجموع = كل الفئات. المتأخر = تعريف الجزء 09. و`byCategory` بيرجع خام | — |
| R12 | **المدى الزمني:** `from`/`to` أيام شاملة بالمنطقة الزمنية للمؤسسة، بقاعدة تداخل R9 (الجزء 09) مترجمة لـ SQL: `(to == null أو (startDate موجود ? startDate <= to : createdAt < نهاية to)) و (from == null أو (dueDate موجود ? dueDate >= from : (updatedAt ?? createdAt) >= بداية from))`. حالة تبديل الحدّين النادرة بـ R9 ما بتتكرر هون | 400 |
| R13 | **بدون توسيع ولا تسريب:** صفوف الأرشيف وكل الأعداد بشرط واحد: `tasks.view` على مستوى النظام، أو `departments.tasks.view`، أو المشروع ضمن مشاريعك المرئية. فلتر مشروع مخفي ← نتيجة فاضية. **منع صريح لـ `tasks.view` على مستوى النظام بيغلب `departments.tasks.view`: لا صفوف ولا أعداد.** كل صف بيحمل `canOpen` = `projects.view` **و**`tasks.view` بالمشروع (متل فتح العمل). رؤية الصفوف متل `GET /work-items` (بـ `tasks.view` وحدها) | — |
| R14 | **صلاحية العرض:** الأرشيف واللوحة والموظفين بدها `departments.view_all`، أو `departments.view` وإنك عضو حالي بالقسم. أسماء الأقسام عامة (lookup)، فالقسم غير المسموح بيرجّع 403 مع سجل أمني | 403 |
| R15 | **التدقيق:** `department.created` · `department.activation` · `department.updated` · `user.transferred` · `workItem.assignment_added` · `workItem.assignment_removed`. صفوف الانتماء ما بتندقَّق (النقل مدقَّق على صف المستخدم). **أحداث التكليف `subjectId` تبعها معرّف صف التكليف مو معرّف العمل**: العمل محفوظ بعمود `work_item_id` بسجل التدقيق (`workItemId` بالبيانات) وعليه بيتفلتر سجل نشاط العمل `GET /work-items/{id}/activity`؛ و`GET /audit` ما فيه باراميتر `workItemId` | — |

## 5. الروابط (`/api/v1`)
**الأقسام** (مجموعة «الأقسام»):
| الرابط | الصلاحية | الطلب ← الرد | ملاحظات |
|---|---|---|---|
| `GET /departments/lookup` | مصادَق | ← `[{ id, name, isActive, isDefault }]` | |
| `GET /departments?q&active&page&pageSize` | view / view_all / manage | ← `Paged<{ id, name, description, isActive, isDefault, activeMemberCount }>` | صاحب view فقط بيشوف قسمه |
| `GET /departments/{id}` | متل القائمة | ← `{ id, name, description, isActive, isDefault, activeMemberCount, version, createdAt, updatedAt }` + ETag | 404 |
| `POST /departments` | `departments.manage` | `{ name, description? }` ← 201 + ETag | 409 |
| `PUT /departments/{id}` | `departments.manage` | If-Match · `{ name, description? }` ← القسم | 409 / 412 / 428 |
| `POST /departments/{id}/deactivate` و`/activate` | `departments.manage` | If-Match ← القسم | R3 |
| `GET /departments/{id}/members?includeFormer&page&pageSize` | R14 | ← `Paged<{ userId, name, title, isActive, from, to }>` | |
| `GET /departments/{id}/archive?projectId&assigneeId&statusCategory&from&to&q&includeArchived&sort&desc&page&pageSize` | R14 | ← `Paged<{ workItemId, ref, title, projectId, projectName, typeId, statusId, statusCategory, priority, dueDate, completedAt, isArchived, isOverdue, canOpen, assignees: [{ userId, assignedAt, unassignedAt, isCurrent }] }>` | `sort`: createdAt، ref، title، dueDate، completedAt، status. `assignees` صفوف هالقسم فقط |
| `GET /departments/{id}/stats?projectId&assigneeId&statusCategory&from&to` | R14 | ← `{ total, pending, inProgress, completed, cancelled, overdue, byCategory, byProject: [{ projectId, projectName, total, completed, overdue }], byEmployee: [{ userId, total, completed, overdue }] }` | R9، R11 |

**المستخدمون:** `POST /users` و`PUT /users/{id}` بياخدوا `departmentId?` (قيمة مختلفة بالتعديل = نقل)؛ ردود المستخدم والقائمة والدليل بتضيف `departmentId`؛ فلتر `GET /users?departmentId=`؛ و`GET /users/{id}/department-history` (`permissions.assign`) ← `[{ departmentId, departmentName, from, to, changedBy }]`.

**عناصر العمل:** `POST /work-items` و`PUT /work-items/{id}` والإجراء الجماعي `assign` بياخدوا `assigneeDepartments?`؛ الرد بيضيف `completedAt`؛ و`GET /work-items/{id}/assignments` (`tasks.view` بالمشروع) ← `[{ id, userId, departmentId, assignedAt, assignedBy, unassignedAt, unassignedBy }]`.

الأخطاء problem+json بالعربي بالصيغة المتفق عليها بالجزء 00:
| الرمز | الحالة | الرسالة |
|---|---|---|
| `Department.NotFound` | 404 | القسم غير موجود. |
| `Department.NameTaken` | 409 | يوجد قسم بهذا الاسم. |
| `Department.Inactive` | 409 | القسم معطّل ولا يقبل موظفين أو تكليفات جديدة. |
| `Department.HasActiveMembers` | 409 | لا يمكن تعطيل قسم فيه {n} موظف نشط. انقل الموظفين أولًا. |
| `Department.DefaultCannotBeDeactivated` | 409 | لا يمكن تعطيل القسم الافتراضي. |
| `WorkItem.AssigneeNotInDepartment` | 400 | المكلَّف لا ينتمي إلى القسم المختار. |
| `WorkItem.AssigneeDepartmentsInvalid` | 400 | أقسام المكلَّفين غير صالحة: كل مدخل لمكلَّف ضمن القائمة، وبدون تكرار. |

## 6. البيانات الأولية
- **دائماً:** القسم الافتراضي «الإدارة العامة»، والمدير تابع إله.
- **تجريبية (`Seed:Demo`):** «تقنية المعلومات» (noura، fahad، mona)، «إدارة المشاريع» (khaled)، «الجودة» (abdullah)، «تحليل الأعمال» (reem). المعرّفات ثابتة بمجموعة خاصة بالأقسام: `…-8020-000000000002` لـ `…005` (مو `8010`: هاي لروابط الـ seed).
- لكل مستخدم بينشئه الـ seeder انتماء مفتوح، وأعمال الـ seed بتاخد صفوف تكليف و`completed_at` للمنجز منها.
- **ترحيل قاعدة موجودة (الـ migration):** إدراج القسم الافتراضي؛ كل المستخدمين عليه؛ انتماء مفتوح لكل مستخدم (`from_at = created_at`)؛ صف تكليف مفتوح لكل `(عمل، مكلَّف)` بقسم المستخدم (`assigned_at = created_at`، **تقريب**)؛ و`completed_at` للمنجز من آخر تغيير حالة لحالته الحالية، وإلا `updated_at`، وإلا `created_at`. يعني **كل التاريخ السابق بينحسب على القسم الافتراضي**.

## 7. سيناريوهات القبول
1. **الأقسام (R2–R4):** إنشاء وتعديل بـ ETag (412/428)؛ اسم مكرّر ← 409؛ تعطيل الافتراضي أو قسم فيه فعّالون ← 409؛ lookup مفتوح لأي مصادَق.
2. **المستخدمون (R1، R5):** إنشاء بدون `departmentId` ← الافتراضي؛ النقل بيكتب التاريخ و`user.transferred`؛ قسم معطّل ← 409.
3. **تاريخ التكليف (R6):** إنشاء بمكلَّفين ← صفوف مفتوحة بأقسامهم؛ التعديل بيسكّر المحذوف؛ الجماعي والتعديل الحساس بيكتبوا صفوف؛ مفاتيح التدقيق موجودة.
4. **التحقق (R7):** قسم غير مطابق ← 400؛ مكلَّف ما تغيّر بعد نقله بيبقى؛ بالجماعي الفشل لكل عنصر.
5. **النقل والتاريخ (R8، R9):** بعد النقل الأرشيف القديم بيعرض العمل واللوحة بتعدّه لحد ما يتغيّر التكليف.
6. **الإحصائيات والمدى (R11، R12):** الأعداد صحيحة وحدود المدى شاملة.
7. **الصلاحيات (R13، R14):** view مقابل view_all مقابل 403؛ مستخدم بلا وصول للمشروع بيشوف 0 صفوف و0 أعداد إلا مع `departments.tasks.view` (و`canOpen = false`)؛ فلتر مشروع مخفي ← فاضي.
8. **التوافق:** كل اختبارات 00–11 بتضل خضراء، و`MigrationTests` ناجح.

## 8. قرارات
- **اعتراض حفظ واحد (`WorkItemAssignmentInterceptor`) لتاريخ التكليف:** مسجّل **أولاً** قبل الأختام والتدقيق والأحداث، فبيغطي كل المسارات الحالية والجاية بنفس المعاملة. **البديل المرفوض:** استدعاء صريح بخمس handlers (سهل ينتسى، والأحداث بتنطلق بعد الـ commit).
- **نسخ قسم المكلَّف بصف التكليف:** حتى النقل ما يعيد كتابة التاريخ.
- **`departmentId` اختياري بالـ API:** حتى الاختبارات والعملاء الحاليين يضلوا شغّالين؛ الواجهة بتلزمه.
- **الأقسام مسطّحة وما بتنحذف** (بدون تسلسل هرمي ولا رئيس قسم).
- **أداء:** الأرشيف `EXISTS` على `(department_id, work_item_id)` مع ترقيم بالخادم (حد 200)، والإحصائيات `GroupBy` بـ SQL، والاعتراض ما بيعمل شي لو ما في عنصر عمل متتبَّع.
- **PostgreSQL فقط** (فهارس جزئية ومصفوفات)، متل باقي المشروع.

## 9. نقاط ربط للأجزاء الجاية (مش ضمن هالجزء)
| الجزء | يستفيد من |
|---|---|
| لاحقاً | فلتر القسم بالتقارير وبـ `GET /work-items`، رؤساء أقسام وتسلسل هرمي، إشعار عند النقل |

## 10. مش ضمن الجزء
تسلسل هرمي للأقسام، رئيس القسم، حذف الأقسام، نقل المهام تلقائياً عند نقل الموظف، إشعارات النقل، فلتر القسم بالتقارير الحالية وقائمة الأعمال، تغييرات `Ipm.RealTime`.

## 11. تعديلات أثناء التنفيذ
**المنجز بالباك اند:** المجال (B1)، والتخزين وتاريخ التكليف والتدقيق والـ seed (B2)، وروابط الأقسام ونقل الموظف (B3)، والتحقق من قسم المكلَّف والأرشيف واللوحة (B4). أمثلة الطلبات: [`http/12-departments.http`](../http/12-departments.http).

1. **انتماء مستخدمي الـ API:** `POST /users` بيفتح انتماء لكل مستخدم جديد، والنقل بيتحمّل غياب الانتماء المفتوح (مستخدم أُنشئ قبل هالتعديل). `GET /departments/{id}/members` مبني على صفوف الانتماء، فلازم الباك اند كله ينشر مع الـ migration.
2. **فهارس إضافية** عن الخطة: `(user_id, from_at)` للانتماءات و`(work_item_id, assigned_at)` للتكليفات (التاريخ الكامل، لأن الفريد جزئي). ما في FK على `project_id` المنسوخ.
3. **الـ seed:** قسم تجريبي اسمه مستعمل من قبل ما بينضاف، ومستخدموه التجريبيون بيروحوا على الافتراضي. وبعد `GrantMissing` بينمسح كاش صلاحيات المديرين.
4. **`Down` بالـ migration** بيشيل مفاتيح `departments.*` من الأدوار قبل ما يرجّع القيد القديم، وبيحذف schema `org`.
5. **تغيير فئة حالة** من الإعدادات ما بيعيد حساب `completed_at` للأعمال الموجودة بهالحالة (بيتحدّث عند الانتقال التالي).
6. **الإنشاء بحالة منجزة (R10):** إذا الحالة الأولى بسير العمل فئتها «منجز» بيتعبّى `completed_at` وقت الإنشاء (بدون حدث تغيير حالة).
7. **حفظ فاشل ثم إعادة:** اعتراض التكليف بيوفّق الصفوف المعلّقة مع المكلَّفين الحاليين. وهو بيعتمد على القيم الأصلية، فعنصر منفصل بينضاف بـ `db.Update()` ما بيكتب تاريخ (ما في مسار بيعمل هيك).
8. **معرّفات الأقسام** صارت بمجموعة `…-8020-…` بدل `…-8010-…` المقترحة بالخطة (المستعملة لروابط الـ seed).
9. **الاختبارات:** وحدة (`DepartmentTests` وإضافات `UserTests` و`WorkItemTests` و`RoleTests`) وتكامل (`Organization/`: `AssignmentHistoryTests` و`DepartmentsMigrationTests` و`RiyadhClockTests` و`DepartmentsTests` و`DepartmentTransferTests` و`DepartmentAssignmentTests` و`DepartmentArchiveAndStatsTests`).
10. **التزامن (R2–R4):** الإنشاء والنقل وتفعيل المستخدم بيقفلوا صف القسم `FOR SHARE`، وتعديل القسم وتفعيله وتعطيله بيقفلوه `FOR NO KEY UPDATE` قبل أي كتابة (`IDepartmentLocks`، بمعاملة وحدة؛ مش `FOR UPDATE` لأنه بيحجز فحوص الـ FK ‏`FOR KEY SHARE` تبع صفوف التكليف وهي ماسكة قفل التدقيق ← deadlock. تغيير الاسم المطبَّع بيرفع القفل لـ `FOR UPDATE` وقت الـ UPDATE، بعد صف التدقيق، وهاد آمن لأن كل حفظ بيكتب صفوف التدقيق قبل الصفوف اللي بتشير لقسم)، فما بيصير مستخدم فعّال بقسم معطّل بطلبين متوازيين، وما بيصير deadlock مع قفل سلسلة التدقيق. وسباق على نفس الاسم (فهرس `ix_departments_normalized_name`) ← 409 `Department.NameTaken`.
11. **تفعيل مستخدم قسمه معطّل** ← 409 `Department.Inactive` (انقله أولاً ثم فعّله).
12. **العرض:** مين ما معه view ولا view_all ولا manage ← 403 على القائمة كمان. صاحب view وحدها بياخد 403 لأي قسم غير قسمه حتى لو مش موجود؛ و404 لمن يحق له العرض.
13. **الأرشيف:** بدون `sort` الأحدث إنشاءً أولاً؛ الأعمال بلا `dueDate` / `completedAt` بتيجي بالآخر بالاتجاهين. `isCurrent` = فترة التكليف مفتوحة. `includeArchived=false` بيخفي الأعمال المؤرشفة (مش أعمال المشاريع المؤرشفة).
14. **اللوحة:** `byProject` فيه `projectName` (للمشاريع المسموح عدّها فقط). فلتر `assigneeId` بيضيّق `byEmployee` على هالموظف. العدّ حسب فئة الحالة مش `completed_at`.
15. **R7:** شكل `assigneeDepartments` بينفحص حتى لو المكلَّفين ما تغيّروا. الفحص والحفظ مش مقفولين مع نقل متزامن: سجل التكليف بياخد قسم المكلَّف وقت الحفظ.
16. **فجوة معروفة (R13):** دور مشروع فيه `tasks.view` بدون `projects.view` (أو منع `projects.view`) بيشوف صفوف المشروع واسمه بالأرشيف واللوحة، متل ما `GET /work-items` بيعرض أعماله؛ بس `canOpen = false`. ما تغيّر شرط الرؤية.

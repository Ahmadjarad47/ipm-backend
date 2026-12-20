# الجزء 15: مطابقة OpenProject — المرحلة 2

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (2026-12-20) (صاحب المشروع طلب «ابدأ المرحلة 2» 2026-12-20 بعد ما وافق مسبقاً على كل المراحل وطلب ما ينسأل؛ القرارات بالقسم 8).
> بيعتمد على: 14 (المرحلة 1 والنقل)، 04، 05، 05b، 08، 12 — كلها مُسلَّمة.

## 1. الهدف

ست ميزات بـ OpenProject مستعملة فعلاً ولسا ما إلها مكان بـ IPM. بعد ما تنبني، أداة النقل بتضيف بياناتها **فوق** الموجود (بدون مسح)، لأن IPM صار فيه شغل جديد:

| # | الميزة | بـ OpenProject |
|---|---|---|
| 15.1 | تسجيل الوقت مع أنواع النشاط | 7 سجلات، 6 أنواع نشاط (Management, Specification, Development, Testing, Support, Other) |
| 15.2 | سجل تغييرات OpenProject (للقراءة) | 1617 نسخة للأعمال، 71 للمشاريع، 214 لملفات |
| 15.3 | التفاعلات على التعليقات | 33 تفاعل على 30 تعليق |
| 15.4 | القسم (المجموعة) كعضو بمشروع | 7 مجموعات أعضاء بمشروع واحد بدور Engineer |
| 15.5 | أكثر من دور للعضو | حالتين |
| 15.6 | سير عمل حسب الدور، والكاتب والمكلّف | الانتقالات بتختلف حسب الدور (Engineer 32، Team Lead 41، Sub Team Lead 52…) + انتقالات للكاتب أو المكلّف |

## 2. الجداول

| الجدول | الأعمدة | القيود |
|---|---|---|
| `config.time_activities` (جديد) | `id`، `name`، `sort_order`، `is_active`، `is_default` + الأختام + `xmin` | `name` فريد (مطبّع)؛ نشاط افتراضي واحد على الأكثر |
| `work.time_entries` (جديد) | `id`، `project_id`، `work_item_id`، `user_id`، `logged_by`، `spent_on date`، `hours numeric(6,2)`، `activity_id null`، `comment varchar(1000)` + الأختام + `xmin` | CHECK `hours > 0 AND hours <= 999`؛ FK للعمل (`RESTRICT`) والمشروع والمستخدم والنشاط؛ فهارس `(work_item_id)`، `(project_id, spent_on)`، `(user_id, spent_on)` |
| `work.comment_reactions` (جديد) | `id`، `comment_id`، `user_id`، `emoji varchar(32)`، `created_at` | `(comment_id, user_id, emoji)` فريد؛ CHECK `emoji` من القائمة (R8)؛ FK للتعليق (`CASCADE`) والمستخدم |
| `work.work_item_history` (جديد، استيراد فقط) | `id`، `work_item_id`، `version`، `at`، `actor_id`، `changes jsonb` (`[{field, from, to}]`)، `source varchar(16)` (`openproject`) | فهرس `(work_item_id, at)`؛ append-only |
| `projects.project_history` (جديد، استيراد فقط) | نفس الأعمدة على `project_id` | فهرس `(project_id, at)` |
| `projects.project_departments` (جديد) | `id`، `project_id`، `department_id`، `role_id` + الأختام | `(project_id, department_id)` فريد؛ FK `CASCADE` للمشروع، `RESTRICT` للقسم والدور |
| `projects.project_members` (تعديل) | + `extra_role_ids uuid[] not null default '{}'`، + `via_department_id uuid null` | FK `via_department_id` → الأقسام |
| `config.workflows.transitions` (تعديل jsonb) | كل انتقال + `rules: [{ roleId, when }]` | `when` من `always author assignee`؛ قائمة فاضية = مفتوح لكل من معه `workflow.transition` |

## 3. الصلاحيات

ثلاث مفاتيح جديدة (مشروع):
| المفتاح | بيفتح | معه بالبذرة |
|---|---|---|
| `time.log` | تسجيل وقته هو، وتعديل وحذف سجلاته | مدير مشروع، عضو فريق |
| `time.view` | رؤية وقت كل الأعضاء بالمشروع | مدير مشروع، معتمد، قارئ |
| `time.manage` | تسجيل وتعديل وحذف وقت غيره | مدير مشروع |

أنواع النشاط: القراءة لأي مسجّل، الكتابة `settings.manage`. التفاعل: رؤية التعليق + `comments.create`. أقسام المشروع: `projects.members.manage`. سجل OpenProject: قراءة العمل/المشروع.

## 4. قواعد العمل

| # | القاعدة | الخطأ |
|---|---|---|
| R1 | **تسجيل الوقت:** العمل مرئي وغير مؤرشف ومشروعه غير مؤرشف؛ الساعات > 0 و≤ 999 بخانتين؛ التاريخ ما بعد اليوم (توقيت المؤسسة)؛ النشاط موجود ومفعّل أو فاضي؛ لنفسك `time.log`، لغيرك `time.manage` وغيرك عضو بالمشروع | 400 `TimeEntry.Invalid`، 403، 422 |
| R2 | **قراءة الوقت:** صاحب السجل بيشوف سجلاته؛ `time.view` بيشوف الكل بالمشروع | — |
| R3 | **تعديل/حذف سجل:** صاحبه مع `time.log`، أو `time.manage`. الحذف فعلي (متل OpenProject) ومسجّل بالتدقيق | 403، 404 |
| R4 | **الوقت المصروف:** العمل بيرجع `spentHours` (مجموع سجلاته)، والأب بـ `totals.spentHours` لكل الأحفاد | — |
| R5 | **نوع النشاط:** الاسم فريد، ما بينحذف بيتعطّل، الافتراضي واحد | 409، 422 |
| R6 | **سجل OpenProject** للقراءة فقط، الأحدث أولاً، القيم كنصوص محلولة وقت النقل (أسماء الحالات والأشخاص) | — |
| R7 | **التفاعل:** إضافة نفس الإيموجي مرتين نجاح؛ الحذف لنفسك فقط؛ التعليق غير محذوف | 404 |
| R8 | **الإيموجي المسموحة:** `thumbs_up thumbs_down heart laugh hooray confused rocket eyes` (نفس OpenProject) | 400 `Reaction.Invalid` |
| R9 | **قسم كعضو:** القسم نشط، والدور نطاقه `project`، وسقف الصلاحيات (04 R8). ربطه بيضيف كل موظف نشط بالقسم عضواً بهالدور (`via_department_id`) إذا مو عضو أصلاً؛ فكّه بيشيل اللي انضافوا عن طريقه فقط (ما عدا المالك) | 422 `Project.DepartmentsInvalid`، 403 |
| R10 | **تزامن القسم:** موظف بينقل لقسم مربوط بمشاريع بينضاف لها، والي بيطلع منه بتنشال عضويته اللي إجت عن طريق القسم القديم. موظف جديد بقسم مربوط بينضاف | — |
| R11 | **أدوار إضافية للعضو:** كل دور إضافي نطاقه `project` وغير مكرر مع الأساسي؛ الصلاحيات بالمشروع = اتحاد كل أدواره؛ سقف الصلاحيات بيشمل الإضافية | 422 `Project.MembersInvalid`، 403 |
| R12 | **قواعد الانتقال:** إذا للانتقال قواعد، المستخدم لازم يملك بالمشروع دوراً من أدوار القواعد، وشرط القاعدة يتحقق (`author`: هو كاتب العمل، `assignee`: هو من المكلّفين). من معه `workflow.transition` على مستوى النظام (مدير النظام) غير مقيّد، متل مدير OpenProject | 422 `WorkItem.TransitionNotAllowed` |
| R13 | **الانتقالات المتاحة:** تفاصيل العمل بترجع `allowedToStatusIds` محسوبة للمستخدم (R12)، حتى ما تعرض الواجهة انتقال ممنوع | — |

## 5. الروابط (`/api/v1`)

| الرابط | الصلاحية | الطلب ← الرد |
|---|---|---|
| `GET /time-activities` | مسجّل | ← `[{ id, name, sortOrder, active, isDefault, version }]` |
| `POST /time-activities` / `PUT /time-activities/{id}` | `settings.manage` | `{ name, sortOrder, active, isDefault }` (If-Match بالتعديل) |
| `GET /work-items/{id}/time-entries` | رؤية العمل | ← `[{ id, workItemId, projectId, userId, userName, spentOn, hours, activityId, activityName, comment, loggedBy, createdAt, version }]` (R2) |
| `POST /work-items/{id}/time-entries` | `time.log` / `time.manage` | `{ spentOn, hours, activityId?, comment?, userId? }` ← 201 |
| `PUT /time-entries/{id}` | R3 | نفس الحقول (If-Match) |
| `DELETE /time-entries/{id}` | R3 | 204 (If-Match) |
| `GET /time-entries` | `time.view` بالمشاريع المرئية (ونفسك دائماً) | ترقيم + `projectId userId from to workItemId` ← سجلات + `totalHours` |
| `GET /work-items/{id}` (تعديل) | | + `spentHours`، `totals.spentHours`، `allowedToStatusIds` |
| `GET /work-items/{id}/openproject-history` | رؤية العمل | ← `[{ id, version, at, actorId, actorName, changes:[{field, from, to}] }]` |
| `GET /projects/{id}/openproject-history` | رؤية المشروع | نفس الشكل |
| `GET /comments` (تعديل) | | كل تعليق + `reactions: [{ emoji, count, userIds, mine }]` |
| `PUT /comments/{id}/reactions/{emoji}` | `comments.create` | 204 (إضافة) |
| `DELETE /comments/{id}/reactions/{emoji}` | `comments.create` | 204 (حذف تفاعلك) |
| `PUT /projects/{id}/departments` | `projects.members.manage` | `{ departments: [{ departmentId, roleId }] }` (القائمة كاملة، If-Match) ← المشروع |
| `PUT /projects/{id}/members` (تعديل) | | كل عضو + `extraRoleIds?` |
| `GET /projects/{id}` (تعديل) | | + `departments: [{ departmentId, roleId }]`، وكل عضو `extraRoleIds`، `viaDepartmentId` |
| `GET/POST/PUT /workflows` (تعديل) | | كل انتقال + `rules: [{ roleId, when }]` |

## 6. البيانات الأولية

- **دايماً:** الصلاحيات الجديدة للأدوار المبنية (migration لمرة وحدة + البذرة)؛ أنواع النشاط الستة بأسماء OpenProject إذا جدول الأنواع فاضي.
- **بالتطوير:** سجلي وقت وتفاعل على بيانات العرض.

## 7. سيناريوهات القبول

1. وقت (R1–R4): عضو بيسجّل 1.5 ساعة لنفسه ← 201 و`spentHours` = 1.5 والأب بيجمعها؛ صفر أو 1000 ← 400؛ تاريخ بكرا ← 400؛ لغيره بدون `time.manage` ← 403؛ قارئ ما بيشوف وقت غيره بدون `time.view`؛ صاحب السجل بيعدّله، وغيره بدون `time.manage` ← 403.
2. أنواع النشاط (R5): اسم مكرر ← 409؛ افتراضي ثاني بيلغي الأول.
3. سجل OpenProject (R6): سطر مستورد بيرجع بالأحدث أولاً باسم الفاعل.
4. التفاعلات (R7، R8): 👍 مرتين = تفاعل واحد؛ `GET /comments` بيرجع العدد و`mine`؛ إيموجي غريب ← 400؛ حذف ← العدد بينقص.
5. قسم كعضو (R9، R10): ربط قسم ← موظفيه أعضاء بالدور؛ فكّه ← بيروحوا ما عدا المضاف مباشرة؛ نقل موظف لقسم مربوط ← بيصير عضو.
6. أدوار إضافية (R11): عضو «قارئ» + دور إضافي فيه `tasks.edit` ← بيقدر يعدّل؛ دور نظام كإضافي ← 422.
7. قواعد الانتقال (R12، R13): انتقال مسموح لـ «مدير مشروع» فقط ← عضو فريق ← 422 و`allowedToStatusIds` ما فيه الهدف؛ قاعدة `author` ← الكاتب بيقدر وغيره لأ؛ مدير النظام دايماً.
8. If-Match على الكتابات الجديدة (412/428)، و`dotnet test` ناجح، و`docs/http/15-openproject-parity-2.http`.

## 8. قرارات

**من صاحب المشروع:** نقل كل OpenProject وبناء كل ناقص (2026-12-19)، «ابدأ المرحلة 2» (2026-12-20)، موافقة مسبقة على كل شي وبدون أسئلة.

**أخدتها أنا (صحّحني):**
1. **سجل OpenProject جدول للاستيراد فقط** جنب سجل التدقيق: التدقيق مسلسل بالهاش ومحمي من التعديل، فما منكتب فيه تاريخ قديم مصطنع. التغييرات الجديدة بـ IPM بتضل بالتدقيق متل قبل.
2. **القسم كعضو بيتحوّل لعضويات فردية** (`via_department_id`) بدل حساب الصلاحية من القسم كل مرة، حتى يضل كل شي بيعتمد على «عضو بالمشروع» (المكلّفون، المسؤول، المتابعون، القوائم) شغّال بدون تغيير. والعضو المباشر بيضل بدوره المباشر.
3. **حذف سجل الوقت فعلي** متل OpenProject، والتدقيق بيحفظ الأثر.
4. **قواعد الانتقال جوّا تعريف سير العمل** (jsonb) بدل جدول، والانتقال بدون قواعد مفتوح (ما بيتغيّر شي لسير العمل الموجود).
5. **مدير النظام غير مقيّد بقواعد الأدوار** (متل مدير OpenProject).
6. **النقل الإضافي** بيكتب بمعرّفات ثابتة (upsert) وما بيمسح شي، وبيحدّث سير العمل المستورد بالقواعد، وبيضيف الأدوار الإضافية وأقسام المشاريع.

## 9. مش ضمن الجزء

تكلفة الوقت والأسعار، مؤقّت الوقت المباشر (ongoing)، تقارير الوقت المتقدمة (بس قائمة بمجموع)، سجل الإصدارات والاجتماعات والمستندات (المرحلة 3)، الإشعارات القديمة (المرحلة 3).

## 11. تعديلات أثناء التنفيذ

1. **تعديل سجل الوقت بيقدر يغيّر الشخص** (`userId` بـ `PUT /time-entries/{id}`): بيحتاج `time.manage` والشخص الجديد عضو بالمشروع (R3)، لأن الواجهة بتسمح لمدير الوقت يصحّح لمين الساعات.
2. **روابط الجزء كل وحدة بمجلّدها** (`Endpoints/Config/TimeActivities/<Operation>`، `Work/TimeEntries/<Operation>`، `Work/History/<Operation>`) حسب اختبار البنية «رابط واحد لكل عملية».
3. **النقل الإضافي** صار خيار `--phase2` بأداة النقل (`tools/Ipm.OpenProjectImport`): بيقرأ OpenProject بس، وبيضيف بمعرّفات ثابتة `on conflict do nothing` وما بيمسح شي. بيضيف: أدوار الوقت للأدوار المستوردة، الأدوار اللي بس سير العمل بيذكرها (متل «Work package editor»)، قواعد الانتقال حسب الدور والكاتب والمكلّف، ربط المجموعات بالمشاريع كأقسام مع `via_department_id`، الأدوار المباشرة الزايدة كإضافية، أنواع النشاط بالاسم، سجلات الوقت، التفاعلات (من سطر السجل للتعليق)، وسجل OpenProject للأعمال والمشاريع كفروقات حقول بقيم مقروءة.
4. **ترقية من المرحلة 1:** بعد النشر والنقل الإضافي لازم يتمسح كاش الصلاحيات (`perm:*` بـ Redis) لأن النسخة القديمة ما فيها `ProjectRoles`.

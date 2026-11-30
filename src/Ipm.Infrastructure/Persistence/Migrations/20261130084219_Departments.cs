using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ipm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Departments : Migration
    {
        /// <summary>The fixed id of the default department (<c>Department.DefaultId</c>), repeated so the migration never changes.</summary>
        private const string DefaultDepartmentId = "01970000-0000-7000-8020-000000000001";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.EnsureSchema(
                name: "org");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "completed_at",
                schema: "work",
                table: "work_items",
                type: "timestamp with time zone",
                nullable: true);

            // Every existing user starts in the default department (inserted below, before the foreign key is created).
            migrationBuilder.AddColumn<Guid>(
                name: "department_id",
                schema: "identity",
                table: "users",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid(DefaultDepartmentId));

            // The default was only there to fill the existing rows: from now on the application names the department.
            migrationBuilder.AlterColumn<Guid>(
                name: "department_id",
                schema: "identity",
                table: "users",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldDefaultValue: new Guid(DefaultDepartmentId));

            migrationBuilder.CreateTable(
                name: "departments",
                schema: "org",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_departments", x => x.id);
                    table.CheckConstraint("ck_departments_default_active", "NOT is_default OR is_active");
                });

            migrationBuilder.Sql(
                $"""
                INSERT INTO org.departments (id, name, normalized_name, description, is_active, is_default, created_at)
                VALUES ('{DefaultDepartmentId}', 'الإدارة العامة', 'الإدارة العامة', '', TRUE, TRUE, now());
                """);

            migrationBuilder.CreateTable(
                name: "department_memberships",
                schema: "org",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    to_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    changed_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_department_memberships", x => x.id);
                    table.ForeignKey(
                        name: "fk_department_memberships_departments_department_id",
                        column: x => x.department_id,
                        principalSchema: "org",
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_department_memberships_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_item_assignments",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    assigned_by = table.Column<Guid>(type: "uuid", nullable: true),
                    unassigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    unassigned_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_item_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_item_assignments_departments_department_id",
                        column: x => x.department_id,
                        principalSchema: "org",
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_item_assignments_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_item_assignments_work_items_work_item_id",
                        column: x => x.work_item_id,
                        principalSchema: "work",
                        principalTable: "work_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_users_department_id",
                schema: "identity",
                table: "users",
                column: "department_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view']::text[]");

            migrationBuilder.CreateIndex(
                name: "ix_department_memberships_department_id_to_at",
                schema: "org",
                table: "department_memberships",
                columns: new[] { "department_id", "to_at" });

            migrationBuilder.CreateIndex(
                name: "ix_department_memberships_user_id_from_at",
                schema: "org",
                table: "department_memberships",
                columns: new[] { "user_id", "from_at" });

            migrationBuilder.CreateIndex(
                name: "ix_department_memberships_user_id_open",
                schema: "org",
                table: "department_memberships",
                column: "user_id",
                unique: true,
                filter: "to_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_departments_is_default",
                schema: "org",
                table: "departments",
                column: "is_default",
                unique: true,
                filter: "is_default");

            migrationBuilder.CreateIndex(
                name: "ix_departments_normalized_name",
                schema: "org",
                table: "departments",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_work_item_assignments_department_id_work_item_id",
                schema: "work",
                table: "work_item_assignments",
                columns: new[] { "department_id", "work_item_id" });

            migrationBuilder.CreateIndex(
                name: "ix_work_item_assignments_department_id_work_item_id_open",
                schema: "work",
                table: "work_item_assignments",
                columns: new[] { "department_id", "work_item_id" },
                filter: "unassigned_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_work_item_assignments_user_id",
                schema: "work",
                table: "work_item_assignments",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_item_assignments_work_item_id_assigned_at",
                schema: "work",
                table: "work_item_assignments",
                columns: new[] { "work_item_id", "assigned_at" });

            migrationBuilder.CreateIndex(
                name: "ix_work_item_assignments_work_item_id_user_id_open",
                schema: "work",
                table: "work_item_assignments",
                columns: new[] { "work_item_id", "user_id" },
                unique: true,
                filter: "unassigned_at IS NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_users_departments_department_id",
                schema: "identity",
                table: "users",
                column: "department_id",
                principalSchema: "org",
                principalTable: "departments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Spec 12 §6: the history of the rows that exist already. None of these tables is audit_log, so its hash chain is untouched.
            // One open membership per user, from the day the account was created.
            migrationBuilder.Sql(
                """
                INSERT INTO org.department_memberships (id, user_id, department_id, from_at)
                SELECT gen_random_uuid(), u.id, u.department_id, u.created_at
                FROM identity.users u;
                """);

            // One open assignment per item and current assignee. The assignment time is not known: the creation of the item stands for it.
            migrationBuilder.Sql(
                """
                INSERT INTO work.work_item_assignments (id, work_item_id, project_id, user_id, department_id, assigned_at, created_at)
                SELECT gen_random_uuid(), i.id, i.project_id, u.id, u.department_id, i.created_at, i.created_at
                FROM work.work_items i
                CROSS JOIN LATERAL (SELECT DISTINCT a.user_id FROM unnest(i.assignee_ids) AS a(user_id)) assignee
                JOIN identity.users u ON u.id = assignee.user_id;
                """);

            // Done items: the latest move into the status they are in, else the last change, else the creation.
            migrationBuilder.Sql(
                """
                UPDATE work.work_items i
                SET completed_at = COALESCE(
                    (SELECT max(c.at) FROM work.work_item_status_changes c WHERE c.work_item_id = i.id AND c.to_status_id = i.status_id),
                    i.updated_at,
                    i.created_at)
                FROM config.statuses s
                WHERE s.id = i.status_id AND s.category = 'done';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_users_departments_department_id",
                schema: "identity",
                table: "users");

            migrationBuilder.DropTable(
                name: "department_memberships",
                schema: "org");

            migrationBuilder.DropTable(
                name: "work_item_assignments",
                schema: "work");

            migrationBuilder.DropTable(
                name: "departments",
                schema: "org");

            migrationBuilder.DropSchema(
                name: "org");

            migrationBuilder.DropIndex(
                name: "ix_users_department_id",
                schema: "identity",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "completed_at",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropColumn(
                name: "department_id",
                schema: "identity",
                table: "users");

            // Roles may hold the department keys by now (system_admin gets them at startup): the old constraint would refuse them.
            migrationBuilder.Sql(
                """
                UPDATE identity.roles
                SET permissions = array_remove(array_remove(array_remove(array_remove(permissions,
                        'departments.view'), 'departments.view_all'), 'departments.manage'), 'departments.tasks.view'),
                    denied = array_remove(array_remove(array_remove(array_remove(denied,
                        'departments.view'), 'departments.view_all'), 'departments.manage'), 'departments.tasks.view')
                WHERE (permissions || denied) && ARRAY['departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view']::text[];
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage']::text[]");
        }
    }
}

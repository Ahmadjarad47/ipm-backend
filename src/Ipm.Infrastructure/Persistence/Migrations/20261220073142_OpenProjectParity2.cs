using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ipm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OpenProjectParity2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.AddColumn<List<Guid>>(
                name: "extra_role_ids",
                schema: "projects",
                table: "project_members",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'::uuid[]");

            migrationBuilder.AddColumn<Guid>(
                name: "via_department_id",
                schema: "projects",
                table: "project_members",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "comment_reactions",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    comment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    emoji = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_comment_reactions", x => x.id);
                    table.CheckConstraint("ck_comment_reactions_emoji", "emoji IN ('thumbs_up', 'thumbs_down', 'heart', 'laugh', 'hooray', 'confused', 'rocket', 'eyes')");
                    table.ForeignKey(
                        name: "fk_comment_reactions_comments_comment_id",
                        column: x => x.comment_id,
                        principalSchema: "work",
                        principalTable: "comments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_comment_reactions_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "project_departments",
                schema: "projects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_project_departments", x => x.id);
                    table.ForeignKey(
                        name: "fk_project_departments_departments_department_id",
                        column: x => x.department_id,
                        principalSchema: "org",
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_project_departments_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_project_departments_roles_role_id",
                        column: x => x.role_id,
                        principalSchema: "identity",
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "project_history",
                schema: "projects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    journal_version = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changes = table.Column<string>(type: "jsonb", nullable: false),
                    source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_project_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_project_history_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_project_history_users_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "time_activities",
                schema: "config",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("pk_time_activities", x => x.id);
                    table.CheckConstraint("ck_time_activities_sort_order", "sort_order >= 0");
                });

            migrationBuilder.CreateTable(
                name: "work_item_history",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    journal_version = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changes = table.Column<string>(type: "jsonb", nullable: false),
                    source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_item_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_item_history_users_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_item_history_work_items_work_item_id",
                        column: x => x.work_item_id,
                        principalSchema: "work",
                        principalTable: "work_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "time_entries",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    logged_by = table.Column<Guid>(type: "uuid", nullable: false),
                    spent_on = table.Column<DateOnly>(type: "date", nullable: false),
                    hours = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_time_entries", x => x.id);
                    table.CheckConstraint("ck_time_entries_hours", "hours > 0 AND hours <= 999");
                    table.ForeignKey(
                        name: "fk_time_entries_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_time_entries_time_activities_activity_id",
                        column: x => x.activity_id,
                        principalSchema: "config",
                        principalTable: "time_activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_time_entries_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_time_entries_work_items_work_item_id",
                        column: x => x.work_item_id,
                        principalSchema: "work",
                        principalTable: "work_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'time.log', 'time.view', 'time.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'time.log', 'time.view', 'time.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[]");

            migrationBuilder.CreateIndex(
                name: "ix_project_members_via_department_id",
                schema: "projects",
                table: "project_members",
                column: "via_department_id");

            migrationBuilder.CreateIndex(
                name: "ix_comment_reactions_comment_id_user_id_emoji",
                schema: "work",
                table: "comment_reactions",
                columns: new[] { "comment_id", "user_id", "emoji" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_comment_reactions_user_id",
                schema: "work",
                table: "comment_reactions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_project_departments_department_id",
                schema: "projects",
                table: "project_departments",
                column: "department_id");

            migrationBuilder.CreateIndex(
                name: "ix_project_departments_project_id_department_id",
                schema: "projects",
                table: "project_departments",
                columns: new[] { "project_id", "department_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_project_departments_role_id",
                schema: "projects",
                table: "project_departments",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_project_history_actor_id",
                schema: "projects",
                table: "project_history",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_project_history_project_id_at",
                schema: "projects",
                table: "project_history",
                columns: new[] { "project_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_time_activities_is_default",
                schema: "config",
                table: "time_activities",
                column: "is_default",
                unique: true,
                filter: "is_default");

            migrationBuilder.CreateIndex(
                name: "ix_time_activities_normalized_name",
                schema: "config",
                table: "time_activities",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_time_entries_activity_id",
                schema: "work",
                table: "time_entries",
                column: "activity_id");

            migrationBuilder.CreateIndex(
                name: "ix_time_entries_project_id_spent_on",
                schema: "work",
                table: "time_entries",
                columns: new[] { "project_id", "spent_on" });

            migrationBuilder.CreateIndex(
                name: "ix_time_entries_user_id_spent_on",
                schema: "work",
                table: "time_entries",
                columns: new[] { "user_id", "spent_on" });

            migrationBuilder.CreateIndex(
                name: "ix_time_entries_work_item_id",
                schema: "work",
                table: "time_entries",
                column: "work_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_item_history_actor_id",
                schema: "work",
                table: "work_item_history",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_item_history_work_item_id_at",
                schema: "work",
                table: "work_item_history",
                columns: new[] { "work_item_id", "at" });

            migrationBuilder.AddForeignKey(
                name: "fk_project_members_departments_via_department_id",
                schema: "projects",
                table: "project_members",
                column: "via_department_id",
                principalSchema: "org",
                principalTable: "departments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Spec 15 §6: the built-in project roles get the time keys once (new installations get them from the seed).
            foreach (var (key, permissions) in new[]
            {
                ("project_manager", new[] { "time.log", "time.view", "time.manage" }),
                ("team_member", new[] { "time.log" }),
                ("approver", new[] { "time.view" }),
                ("viewer", new[] { "time.view" }),
            })
            {
                foreach (var permission in permissions)
                {
                    migrationBuilder.Sql(
                        $"UPDATE identity.roles SET permissions = array_append(permissions, '{permission}') " +
                        $"WHERE key = '{key}' AND NOT ('{permission}' = ANY (permissions)) AND NOT ('{permission}' = ANY (denied));");
                }
            }

            // Spec 15 §6: the activities of OpenProject, when there are none yet.
            migrationBuilder.Sql(
                "INSERT INTO config.time_activities (id, name, normalized_name, sort_order, is_active, is_default, created_at) " +
                "SELECT gen_random_uuid(), n, upper(n), o, true, o = 1, now() FROM (VALUES ('Management', 1), ('Specification', 2), " +
                "('Development', 3), ('Testing', 4), ('Support', 5), ('Other', 6)) AS a(n, o) " +
                "WHERE NOT EXISTS (SELECT 1 FROM config.time_activities);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old permission check does not know the time keys.
            migrationBuilder.Sql(
                "UPDATE identity.roles SET permissions = array_remove(array_remove(array_remove(permissions, 'time.log'), 'time.view'), 'time.manage'), " +
                "denied = array_remove(array_remove(array_remove(denied, 'time.log'), 'time.view'), 'time.manage');");

            migrationBuilder.DropForeignKey(
                name: "fk_project_members_departments_via_department_id",
                schema: "projects",
                table: "project_members");

            migrationBuilder.DropTable(
                name: "comment_reactions",
                schema: "work");

            migrationBuilder.DropTable(
                name: "project_departments",
                schema: "projects");

            migrationBuilder.DropTable(
                name: "project_history",
                schema: "projects");

            migrationBuilder.DropTable(
                name: "time_entries",
                schema: "work");

            migrationBuilder.DropTable(
                name: "work_item_history",
                schema: "work");

            migrationBuilder.DropTable(
                name: "time_activities",
                schema: "config");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.DropIndex(
                name: "ix_project_members_via_department_id",
                schema: "projects",
                table: "project_members");

            migrationBuilder.DropColumn(
                name: "extra_role_ids",
                schema: "projects",
                table: "project_members");

            migrationBuilder.DropColumn(
                name: "via_department_id",
                schema: "projects",
                table: "project_members");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[]");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ipm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OpenProjectParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.AddColumn<Guid>(
                name: "accountable_id",
                schema: "work",
                table: "work_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "estimate_hours",
                schema: "work",
                table: "work_items",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "progress_percent",
                schema: "work",
                table: "work_items",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "remaining_hours",
                schema: "work",
                table: "work_items",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "version_id",
                schema: "work",
                table: "work_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "progress_mode",
                schema: "config",
                table: "system_settings",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "manual");

            migrationBuilder.AddColumn<short>(
                name: "progress_percent",
                schema: "config",
                table: "statuses",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "fields",
                schema: "projects",
                table: "projects",
                type: "jsonb",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "health",
                schema: "projects",
                table: "projects",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "health_note",
                schema: "projects",
                table: "projects",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "health_updated_at",
                schema: "projects",
                table: "projects",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "health_updated_by",
                schema: "projects",
                table: "projects",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "parent_id",
                schema: "projects",
                table: "projects",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "project_field_sections",
                schema: "config",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_project_field_sections", x => x.id);
                    table.CheckConstraint("ck_project_field_sections_sort_order", "sort_order >= 0");
                });

            migrationBuilder.CreateTable(
                name: "versions",
                schema: "projects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    due_date = table.Column<DateOnly>(type: "date", nullable: true),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_versions", x => x.id);
                    table.CheckConstraint("ck_versions_dates", "start_date IS NULL OR due_date IS NULL OR due_date >= start_date");
                    table.CheckConstraint("ck_versions_name", "char_length(name) BETWEEN 1 AND 60");
                    table.CheckConstraint("ck_versions_status", "status IN ('open', 'locked', 'closed')");
                    table.ForeignKey(
                        name: "fk_versions_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_item_attachments",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_item_attachments", x => x.id);
                    table.CheckConstraint("ck_work_item_attachments_file_name", "char_length(file_name) BETWEEN 1 AND 255");
                    table.CheckConstraint("ck_work_item_attachments_sha256", "char_length(sha256) = 64");
                    table.CheckConstraint("ck_work_item_attachments_size", "size_bytes > 0");
                    table.ForeignKey(
                        name: "fk_work_item_attachments_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_item_attachments_users_uploaded_by",
                        column: x => x.uploaded_by,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_item_attachments_work_items_work_item_id",
                        column: x => x.work_item_id,
                        principalSchema: "work",
                        principalTable: "work_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_item_watchers",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_item_watchers", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_item_watchers_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_item_watchers_work_items_work_item_id",
                        column: x => x.work_item_id,
                        principalSchema: "work",
                        principalTable: "work_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "project_fields",
                schema: "config",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(31)", maxLength: 31, nullable: false),
                    label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    is_multiple = table.Column<bool>(type: "boolean", nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    section_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    options = table.Column<string>(type: "jsonb", nullable: false),
                    hint = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    min = table.Column<decimal>(type: "numeric", nullable: true),
                    max = table.Column<decimal>(type: "numeric", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_project_fields", x => x.id);
                    table.CheckConstraint("ck_project_fields_key", "key ~ '^[a-z][a-z0-9_]{1,30}$'");
                    table.CheckConstraint("ck_project_fields_multiple", "NOT is_multiple OR type IN ('select', 'user')");
                    table.CheckConstraint("ck_project_fields_sort_order", "sort_order >= 0");
                    table.CheckConstraint("ck_project_fields_type", "type IN ('text', 'number', 'date', 'boolean', 'select', 'user')");
                    table.ForeignKey(
                        name: "fk_project_fields_project_field_sections_section_id",
                        column: x => x.section_id,
                        principalSchema: "config",
                        principalTable: "project_field_sections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_items_accountable_id",
                schema: "work",
                table: "work_items",
                column: "accountable_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_items_version_id",
                schema: "work",
                table: "work_items",
                column: "version_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_items_hours",
                schema: "work",
                table: "work_items",
                sql: "(estimate_hours IS NULL OR estimate_hours BETWEEN 0 AND 99999) AND (remaining_hours IS NULL OR remaining_hours BETWEEN 0 AND 99999)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_items_progress",
                schema: "work",
                table: "work_items",
                sql: "progress_percent IS NULL OR progress_percent BETWEEN 0 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_items_remaining",
                schema: "work",
                table: "work_items",
                sql: "estimate_hours IS NULL OR remaining_hours IS NULL OR remaining_hours <= estimate_hours");

            migrationBuilder.AddCheckConstraint(
                name: "ck_statuses_progress",
                schema: "config",
                table: "statuses",
                sql: "progress_percent IS NULL OR progress_percent BETWEEN 0 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[]");

            migrationBuilder.CreateIndex(
                name: "ix_projects_parent_id",
                schema: "projects",
                table: "projects",
                column: "parent_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_projects_health",
                schema: "projects",
                table: "projects",
                sql: "health IS NULL OR health IN ('on-track', 'at-risk', 'off-track', 'not-started', 'finished', 'discontinued')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_projects_parent",
                schema: "projects",
                table: "projects",
                sql: "parent_id IS NULL OR parent_id <> id");

            migrationBuilder.CreateIndex(
                name: "ix_project_field_sections_normalized_name",
                schema: "config",
                table: "project_field_sections",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_project_fields_key",
                schema: "config",
                table: "project_fields",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_project_fields_section_id",
                schema: "config",
                table: "project_fields",
                column: "section_id");

            migrationBuilder.CreateIndex(
                name: "ix_versions_project_id_normalized_name",
                schema: "projects",
                table: "versions",
                columns: new[] { "project_id", "normalized_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_work_item_attachments_project_id",
                schema: "work",
                table: "work_item_attachments",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_item_attachments_storage_key",
                schema: "work",
                table: "work_item_attachments",
                column: "storage_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_work_item_attachments_uploaded_by",
                schema: "work",
                table: "work_item_attachments",
                column: "uploaded_by");

            migrationBuilder.CreateIndex(
                name: "ix_work_item_attachments_work_item_id",
                schema: "work",
                table: "work_item_attachments",
                column: "work_item_id",
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_work_item_watchers_user_id",
                schema: "work",
                table: "work_item_watchers",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_item_watchers_work_item_id_user_id",
                schema: "work",
                table: "work_item_watchers",
                columns: new[] { "work_item_id", "user_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_projects_projects_parent_id",
                schema: "projects",
                table: "projects",
                column: "parent_id",
                principalSchema: "projects",
                principalTable: "projects",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_work_items_users_accountable_id",
                schema: "work",
                table: "work_items",
                column: "accountable_id",
                principalSchema: "identity",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_work_items_versions_version_id",
                schema: "work",
                table: "work_items",
                column: "version_id",
                principalSchema: "projects",
                principalTable: "versions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Spec 14 §6: the built-in project manager role gets the new key once (new installations get it from the seed).
            migrationBuilder.Sql(
                "UPDATE identity.roles SET permissions = array_append(permissions, 'versions.manage') " +
                "WHERE key = 'project_manager' AND NOT ('versions.manage' = ANY (permissions)) AND NOT ('versions.manage' = ANY (denied));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old permission check does not know the new key.
            migrationBuilder.Sql(
                "UPDATE identity.roles SET permissions = array_remove(permissions, 'versions.manage'), denied = array_remove(denied, 'versions.manage');");

            migrationBuilder.DropForeignKey(
                name: "fk_projects_projects_parent_id",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropForeignKey(
                name: "fk_work_items_users_accountable_id",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropForeignKey(
                name: "fk_work_items_versions_version_id",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropTable(
                name: "project_fields",
                schema: "config");

            migrationBuilder.DropTable(
                name: "versions",
                schema: "projects");

            migrationBuilder.DropTable(
                name: "work_item_attachments",
                schema: "work");

            migrationBuilder.DropTable(
                name: "work_item_watchers",
                schema: "work");

            migrationBuilder.DropTable(
                name: "project_field_sections",
                schema: "config");

            migrationBuilder.DropIndex(
                name: "ix_work_items_accountable_id",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropIndex(
                name: "ix_work_items_version_id",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_items_hours",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_items_progress",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_items_remaining",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_statuses_progress",
                schema: "config",
                table: "statuses");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.DropIndex(
                name: "ix_projects_parent_id",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropCheckConstraint(
                name: "ck_projects_health",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropCheckConstraint(
                name: "ck_projects_parent",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "accountable_id",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropColumn(
                name: "estimate_hours",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropColumn(
                name: "progress_percent",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropColumn(
                name: "remaining_hours",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropColumn(
                name: "version_id",
                schema: "work",
                table: "work_items");

            migrationBuilder.DropColumn(
                name: "progress_mode",
                schema: "config",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "progress_percent",
                schema: "config",
                table: "statuses");

            migrationBuilder.DropColumn(
                name: "fields",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "health",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "health_note",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "health_updated_at",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "health_updated_by",
                schema: "projects",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "parent_id",
                schema: "projects",
                table: "projects");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[]");
        }
    }
}

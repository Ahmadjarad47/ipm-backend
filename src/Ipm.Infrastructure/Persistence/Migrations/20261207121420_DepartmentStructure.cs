using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ipm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DepartmentStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.CreateTable(
                name: "department_folders",
                schema: "org",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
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
                    table.PrimaryKey("pk_department_folders", x => x.id);
                    table.ForeignKey(
                        name: "fk_department_folders_department_folders_parent_id",
                        column: x => x.parent_id,
                        principalSchema: "org",
                        principalTable: "department_folders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_department_folders_departments_department_id",
                        column: x => x.department_id,
                        principalSchema: "org",
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "department_files",
                schema: "org",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    folder_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("pk_department_files", x => x.id);
                    table.CheckConstraint("ck_department_files_size_positive", "size_bytes > 0");
                    table.ForeignKey(
                        name: "fk_department_files_department_folders_folder_id",
                        column: x => x.folder_id,
                        principalSchema: "org",
                        principalTable: "department_folders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_department_files_departments_department_id",
                        column: x => x.department_id,
                        principalSchema: "org",
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[]");

            // Spec 13 §3: the built-in pmo and staff roles may upload to their own department. Existing installations get the key once here
            // (a new database gets it from the seed); an administrator who took it away or denied it later is not overruled at every start.
            migrationBuilder.Sql(
                """
                UPDATE identity.roles
                SET permissions = array_append(permissions, 'structure.upload')
                WHERE id IN ('01970000-0000-7000-8000-000000000002', '01970000-0000-7000-8000-000000000003')
                  AND NOT permissions @> ARRAY['structure.upload']::text[];
                """);

            migrationBuilder.CreateIndex(
                name: "ix_department_files_department_id",
                schema: "org",
                table: "department_files",
                column: "department_id");

            migrationBuilder.CreateIndex(
                name: "ix_department_files_folder_id",
                schema: "org",
                table: "department_files",
                column: "folder_id",
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_department_files_storage_key",
                schema: "org",
                table: "department_files",
                column: "storage_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_department_folders_department_id",
                schema: "org",
                table: "department_folders",
                column: "department_id");

            migrationBuilder.CreateIndex(
                name: "ix_department_folders_sibling_name",
                schema: "org",
                table: "department_folders",
                columns: new[] { "department_id", "parent_id", "normalized_name" },
                unique: true,
                filter: "deleted_at IS NULL")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_department_folders_parent_id",
                schema: "org",
                table: "department_folders",
                column: "parent_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "department_files",
                schema: "org");

            migrationBuilder.DropTable(
                name: "department_folders",
                schema: "org");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            // Roles may hold the structure keys by now (system_admin gets them at startup): the old constraint would refuse them.
            migrationBuilder.Sql(
                """
                UPDATE identity.roles
                SET permissions = array_remove(array_remove(permissions, 'structure.manage'), 'structure.upload'),
                    denied = array_remove(array_remove(denied, 'structure.manage'), 'structure.upload')
                WHERE (permissions || denied) && ARRAY['structure.manage', 'structure.upload']::text[];
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view']::text[]");
        }
    }
}

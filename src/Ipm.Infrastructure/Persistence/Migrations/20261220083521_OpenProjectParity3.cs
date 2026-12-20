using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ipm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OpenProjectParity3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.AddColumn<List<int>>(
                name: "working_days",
                schema: "config",
                table: "system_settings",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{1,2,3,4,7}'::integer[]");

            migrationBuilder.AddColumn<Guid>(
                name: "grants_role_id",
                schema: "config",
                table: "project_fields",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "document_types",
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
                    table.PrimaryKey("pk_document_types", x => x.id);
                    table.CheckConstraint("ck_document_types_sort_order", "sort_order >= 0");
                });

            migrationBuilder.CreateTable(
                name: "meetings",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    watcher_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false, defaultValueSql: "'{}'::uuid[]"),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_meetings", x => x.id);
                    table.CheckConstraint("ck_meetings_duration", "duration_minutes BETWEEN 1 AND 1440");
                    table.CheckConstraint("ck_meetings_state", "state IN ('open', 'closed')");
                    table.ForeignKey(
                        name: "fk_meetings_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_meetings_users_author_id",
                        column: x => x.author_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "project_favorites",
                schema: "projects",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_project_favorites", x => new { x.user_id, x.project_id });
                    table.ForeignKey(
                        name: "fk_project_favorites_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_project_favorites_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "saved_views",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_public = table.Column<bool>(type: "boolean", nullable: false),
                    state = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_saved_views", x => x.id);
                    table.CheckConstraint("ck_saved_views_state", "octet_length(state::text) <= 16384");
                    table.ForeignKey(
                        name: "fk_saved_views_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_saved_views_users_owner_id",
                        column: x => x.owner_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "documents",
                schema: "projects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    body = table.Column<string>(type: "text", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("pk_documents", x => x.id);
                    table.CheckConstraint("ck_documents_body", "char_length(body) <= 50000");
                    table.ForeignKey(
                        name: "fk_documents_document_types_type_id",
                        column: x => x.type_id,
                        principalSchema: "config",
                        principalTable: "document_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documents_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documents_users_author_id",
                        column: x => x.author_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "meeting_agenda_items",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    meeting_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    notes = table.Column<string>(type: "text", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: true),
                    presenter_id = table.Column<Guid>(type: "uuid", nullable: true),
                    work_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    position = table.Column<int>(type: "integer", nullable: false),
                    in_backlog = table.Column<bool>(type: "boolean", nullable: false),
                    outcome = table.Column<string>(type: "text", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_meeting_agenda_items", x => x.id);
                    table.CheckConstraint("ck_meeting_agenda_items_duration", "duration_minutes IS NULL OR duration_minutes BETWEEN 1 AND 1440");
                    table.CheckConstraint("ck_meeting_agenda_items_notes", "char_length(notes) <= 50000");
                    table.CheckConstraint("ck_meeting_agenda_items_outcome", "char_length(outcome) <= 50000");
                    table.CheckConstraint("ck_meeting_agenda_items_subject", "char_length(title) > 0 OR work_item_id IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_meeting_agenda_items_meetings_meeting_id",
                        column: x => x.meeting_id,
                        principalSchema: "work",
                        principalTable: "meetings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_meeting_agenda_items_users_presenter_id",
                        column: x => x.presenter_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_meeting_agenda_items_work_items_work_item_id",
                        column: x => x.work_item_id,
                        principalSchema: "work",
                        principalTable: "work_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "meeting_participants",
                schema: "work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    meeting_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invited = table.Column<bool>(type: "boolean", nullable: false),
                    attended = table.Column<bool>(type: "boolean", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_meeting_participants", x => x.id);
                    table.ForeignKey(
                        name: "fk_meeting_participants_meetings_meeting_id",
                        column: x => x.meeting_id,
                        principalSchema: "work",
                        principalTable: "meetings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_meeting_participants_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "document_attachments",
                schema: "projects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("pk_document_attachments", x => x.id);
                    table.CheckConstraint("ck_document_attachments_file_name", "char_length(file_name) BETWEEN 1 AND 255");
                    table.CheckConstraint("ck_document_attachments_sha256", "char_length(sha256) = 64");
                    table.CheckConstraint("ck_document_attachments_size", "size_bytes > 0");
                    table.ForeignKey(
                        name: "fk_document_attachments_documents_document_id",
                        column: x => x.document_id,
                        principalSchema: "projects",
                        principalTable: "documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_document_attachments_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "projects",
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_document_attachments_users_uploaded_by",
                        column: x => x.uploaded_by,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_system_settings_working_days",
                schema: "config",
                table: "system_settings",
                sql: "cardinality(working_days) >= 1 AND working_days <@ ARRAY[1, 2, 3, 4, 5, 6, 7]");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'time.log', 'time.view', 'time.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'views.publish', 'meetings.view', 'meetings.manage', 'documents.view', 'documents.manage', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'time.log', 'time.view', 'time.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'views.publish', 'meetings.view', 'meetings.manage', 'documents.view', 'documents.manage', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[]");

            migrationBuilder.CreateIndex(
                name: "ix_project_fields_grants_role_id",
                schema: "config",
                table: "project_fields",
                column: "grants_role_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_project_fields_grants_role",
                schema: "config",
                table: "project_fields",
                sql: "grants_role_id IS NULL OR type = 'user'");

            migrationBuilder.CreateIndex(
                name: "ix_document_attachments_document_id",
                schema: "projects",
                table: "document_attachments",
                column: "document_id",
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_document_attachments_project_id",
                schema: "projects",
                table: "document_attachments",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_document_attachments_storage_key",
                schema: "projects",
                table: "document_attachments",
                column: "storage_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_document_attachments_uploaded_by",
                schema: "projects",
                table: "document_attachments",
                column: "uploaded_by");

            migrationBuilder.CreateIndex(
                name: "ix_document_types_is_default",
                schema: "config",
                table: "document_types",
                column: "is_default",
                unique: true,
                filter: "is_default");

            migrationBuilder.CreateIndex(
                name: "ix_document_types_normalized_name",
                schema: "config",
                table: "document_types",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_documents_author_id",
                schema: "projects",
                table: "documents",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_documents_project_id",
                schema: "projects",
                table: "documents",
                column: "project_id",
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_documents_type_id",
                schema: "projects",
                table: "documents",
                column: "type_id");

            migrationBuilder.CreateIndex(
                name: "ix_meeting_agenda_items_meeting_id_position",
                schema: "work",
                table: "meeting_agenda_items",
                columns: new[] { "meeting_id", "position" });

            migrationBuilder.CreateIndex(
                name: "ix_meeting_agenda_items_presenter_id",
                schema: "work",
                table: "meeting_agenda_items",
                column: "presenter_id");

            migrationBuilder.CreateIndex(
                name: "ix_meeting_agenda_items_work_item_id",
                schema: "work",
                table: "meeting_agenda_items",
                column: "work_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_meeting_participants_meeting_id_user_id",
                schema: "work",
                table: "meeting_participants",
                columns: new[] { "meeting_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_meeting_participants_user_id",
                schema: "work",
                table: "meeting_participants",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_meetings_author_id",
                schema: "work",
                table: "meetings",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_meetings_project_id_starts_at",
                schema: "work",
                table: "meetings",
                columns: new[] { "project_id", "starts_at" });

            migrationBuilder.CreateIndex(
                name: "ix_project_favorites_project_id",
                schema: "projects",
                table: "project_favorites",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_saved_views_owner_id",
                schema: "work",
                table: "saved_views",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_saved_views_project_id",
                schema: "work",
                table: "saved_views",
                column: "project_id",
                filter: "is_public");

            migrationBuilder.AddForeignKey(
                name: "fk_project_fields_roles_grants_role_id",
                schema: "config",
                table: "project_fields",
                column: "grants_role_id",
                principalSchema: "identity",
                principalTable: "roles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Spec 16 §6: the built-in project roles get the meeting, document and view keys once (new installations get them from the seed).
            foreach (var (key, permissions) in new[]
            {
                ("project_manager", new[] { "meetings.view", "meetings.manage", "documents.view", "documents.manage", "views.publish" }),
                ("team_member", new[] { "meetings.view", "meetings.manage", "documents.view", "documents.manage" }),
                ("approver", new[] { "meetings.view", "documents.view" }),
                ("viewer", new[] { "meetings.view", "documents.view" }),
            })
            {
                foreach (var permission in permissions)
                {
                    migrationBuilder.Sql(
                        $"UPDATE identity.roles SET permissions = array_append(permissions, '{permission}') " +
                        $"WHERE key = '{key}' AND NOT ('{permission}' = ANY (permissions)) AND NOT ('{permission}' = ANY (denied));");
                }
            }

            // Spec 16 §6: the document types of OpenProject (Note is the default), when there are none yet.
            migrationBuilder.Sql(
                "INSERT INTO config.document_types (id, name, normalized_name, sort_order, is_active, is_default, created_at) " +
                "SELECT gen_random_uuid(), n, upper(n), o, true, o = 1, now() FROM (VALUES ('Note', 1), ('Idea', 2), ('Proposal', 3), " +
                "('Specification', 4), ('Report', 5), ('Documentation', 6)) AS a(n, o) " +
                "WHERE NOT EXISTS (SELECT 1 FROM config.document_types);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old permission check does not know the new keys.
            migrationBuilder.Sql(
                "UPDATE identity.roles SET " +
                "permissions = array_remove(array_remove(array_remove(array_remove(array_remove(permissions, 'meetings.view'), 'meetings.manage'), 'documents.view'), 'documents.manage'), 'views.publish'), " +
                "denied = array_remove(array_remove(array_remove(array_remove(array_remove(denied, 'meetings.view'), 'meetings.manage'), 'documents.view'), 'documents.manage'), 'views.publish');");

            migrationBuilder.DropForeignKey(
                name: "fk_project_fields_roles_grants_role_id",
                schema: "config",
                table: "project_fields");

            migrationBuilder.DropTable(
                name: "document_attachments",
                schema: "projects");

            migrationBuilder.DropTable(
                name: "meeting_agenda_items",
                schema: "work");

            migrationBuilder.DropTable(
                name: "meeting_participants",
                schema: "work");

            migrationBuilder.DropTable(
                name: "project_favorites",
                schema: "projects");

            migrationBuilder.DropTable(
                name: "saved_views",
                schema: "work");

            migrationBuilder.DropTable(
                name: "documents",
                schema: "projects");

            migrationBuilder.DropTable(
                name: "meetings",
                schema: "work");

            migrationBuilder.DropTable(
                name: "document_types",
                schema: "config");

            migrationBuilder.DropCheckConstraint(
                name: "ck_system_settings_working_days",
                schema: "config",
                table: "system_settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles");

            migrationBuilder.DropIndex(
                name: "ix_project_fields_grants_role_id",
                schema: "config",
                table: "project_fields");

            migrationBuilder.DropCheckConstraint(
                name: "ck_project_fields_grants_role",
                schema: "config",
                table: "project_fields");

            migrationBuilder.DropColumn(
                name: "working_days",
                schema: "config",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "grants_role_id",
                schema: "config",
                table: "project_fields");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roles_permissions_known",
                schema: "identity",
                table: "roles",
                sql: "permissions <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'time.log', 'time.view', 'time.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[] AND denied <@ ARRAY['projects.view', 'projects.create', 'projects.edit', 'projects.archive', 'projects.members.manage', 'versions.manage', 'time.log', 'time.view', 'time.manage', 'tasks.view', 'tasks.create', 'tasks.edit', 'tasks.assign', 'tasks.delete', 'statuses.manage', 'workflows.manage', 'workflow.transition', 'approvals.request', 'approvals.view', 'approvals.decide', 'approvals.configure', 'comments.create', 'comments.edit_own', 'files.upload', 'files.download', 'files.delete', 'git.view', 'git.manage', 'git.sync', 'roles.manage', 'permissions.assign', 'audit.view', 'audit.export', 'audit.override', 'settings.manage', 'dashboard.view', 'reports.view', 'reports.export', 'workitem.types.view', 'workitem.types.manage', 'workitem.fields.manage', 'project.workitemtypes.configure', 'workitem.relations.view', 'workitem.relations.create', 'workitem.relations.delete', 'workitem.relationtypes.manage', 'departments.view', 'departments.view_all', 'departments.manage', 'departments.tasks.view', 'structure.manage', 'structure.upload']::text[]");
        }
    }
}

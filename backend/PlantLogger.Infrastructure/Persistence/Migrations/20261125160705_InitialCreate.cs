using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlantLogger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Level = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Category = table.Column<int>(type: "int", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ExceptionDetails = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PendingReadings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlcId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParameterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NumericValue = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    Quality = table.Column<int>(type: "int", nullable: false),
                    CollectionBatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataSource = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastRetryUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PendingReadings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PLCConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Manufacturer = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: false),
                    Port = table.Column<int>(type: "int", nullable: false),
                    UnitId = table.Column<byte>(type: "tinyint", nullable: false),
                    ConnectionTimeoutMs = table.Column<int>(type: "int", nullable: false),
                    RequestTimeoutMs = table.Column<int>(type: "int", nullable: false),
                    ReconnectionIntervalMs = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsSimulationMode = table.Column<bool>(type: "bit", nullable: false),
                    LastSuccessfulCommunicationUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLCConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PLCParameters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlcId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLCParameters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PLCParameters_PLCConfigurations_PlcId",
                        column: x => x.PlcId,
                        principalTable: "PLCConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PLCRegisterMappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlcId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParameterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FunctionCode = table.Column<byte>(type: "tinyint", nullable: false),
                    RegisterAddress = table.Column<int>(type: "int", nullable: false),
                    AddressConvention = table.Column<int>(type: "int", nullable: false),
                    DataType = table.Column<int>(type: "int", nullable: false),
                    WordOrder = table.Column<int>(type: "int", nullable: false),
                    ByteOrder = table.Column<int>(type: "int", nullable: false),
                    ScalingFactor = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    Offset = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    HardwareVerified = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLCRegisterMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PLCRegisterMappings_PLCConfigurations_PlcId",
                        column: x => x.PlcId,
                        principalTable: "PLCConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PLCRegisterMappings_PLCParameters_ParameterId",
                        column: x => x.ParameterId,
                        principalTable: "PLCParameters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProcessReadings",
                columns: table => new
                {
                    ReadingId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlcId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParameterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NumericValue = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    Quality = table.Column<int>(type: "int", nullable: false),
                    CollectionBatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataSource = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessReadings", x => x.ReadingId);
                    table.ForeignKey(
                        name: "FK_ProcessReadings_PLCConfigurations_PlcId",
                        column: x => x.PlcId,
                        principalTable: "PLCConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcessReadings_PLCParameters_ParameterId",
                        column: x => x.ParameterId,
                        principalTable: "PLCParameters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationLogs_Category_TimestampUtc",
                table: "ApplicationLogs",
                columns: new[] { "Category", "TimestampUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationLogs_TimestampUtc",
                table: "ApplicationLogs",
                column: "TimestampUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationSettings_Key",
                table: "ApplicationSettings",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PendingReadings_CollectionBatchId_ParameterId",
                table: "PendingReadings",
                columns: new[] { "CollectionBatchId", "ParameterId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PendingReadings_CreatedAtUtc",
                table: "PendingReadings",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_PLCConfigurations_IsActive",
                table: "PLCConfigurations",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_PLCParameters_PlcId_Name",
                table: "PLCParameters",
                columns: new[] { "PlcId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PLCRegisterMappings_ParameterId",
                table: "PLCRegisterMappings",
                column: "ParameterId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PLCRegisterMappings_PlcId_IsEnabled",
                table: "PLCRegisterMappings",
                columns: new[] { "PlcId", "IsEnabled" });

            migrationBuilder.CreateIndex(
                name: "IX_PLCRegisterMappings_PlcId_ParameterId",
                table: "PLCRegisterMappings",
                columns: new[] { "PlcId", "ParameterId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessReadings_CollectionBatchId",
                table: "ProcessReadings",
                column: "CollectionBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessReadings_Dedup",
                table: "ProcessReadings",
                columns: new[] { "PlcId", "ParameterId", "RecordTimeUtc", "CollectionBatchId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessReadings_ParameterId_RecordTimeUtc",
                table: "ProcessReadings",
                columns: new[] { "ParameterId", "RecordTimeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProcessReadings_PlcId_RecordTimeUtc",
                table: "ProcessReadings",
                columns: new[] { "PlcId", "RecordTimeUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationLogs");

            migrationBuilder.DropTable(
                name: "ApplicationSettings");

            migrationBuilder.DropTable(
                name: "PendingReadings");

            migrationBuilder.DropTable(
                name: "PLCRegisterMappings");

            migrationBuilder.DropTable(
                name: "ProcessReadings");

            migrationBuilder.DropTable(
                name: "PLCParameters");

            migrationBuilder.DropTable(
                name: "PLCConfigurations");
        }
    }
}

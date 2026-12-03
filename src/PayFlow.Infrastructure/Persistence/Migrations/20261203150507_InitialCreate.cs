using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TABLE IF NOT EXISTS payments (
                    "Id" uuid NOT NULL,
                    "CustomerName" character varying(120) NOT NULL,
                    "CustomerEmail" character varying(180) NOT NULL,
                    "Amount" numeric(18,2) NOT NULL,
                    "Currency" character varying(3) NOT NULL,
                    "Method" character varying(30) NOT NULL,
                    "Description" character varying(250) NOT NULL,
                    "Reference" character varying(40) NOT NULL,
                    "GatewayPaymentId" character varying(100),
                    "Status" character varying(30) NOT NULL,
                    "PixCode" text,
                    "FailureReason" character varying(500),
                    "Simulated" boolean NOT NULL DEFAULT FALSE,
                    "CreatedAt" timestamp with time zone NOT NULL,
                    "UpdatedAt" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_payments" PRIMARY KEY ("Id")
                );

                ALTER TABLE payments
                    ADD COLUMN IF NOT EXISTS "Simulated" boolean NOT NULL DEFAULT FALSE;

                UPDATE payments
                    SET "Simulated" = TRUE
                    WHERE "GatewayPaymentId" IS NOT NULL;

                CREATE INDEX IF NOT EXISTS "IX_payments_CreatedAt"
                    ON payments ("CreatedAt");

                CREATE UNIQUE INDEX IF NOT EXISTS "IX_payments_Reference"
                    ON payments ("Reference");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP TABLE IF EXISTS payments;""");
        }
    }
}

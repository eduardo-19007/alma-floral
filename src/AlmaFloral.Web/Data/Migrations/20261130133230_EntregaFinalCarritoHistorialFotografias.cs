using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlmaFloral.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class EntregaFinalCarritoHistorialFotografias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FotoVersion",
                table: "Producto",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaveRegistro",
                table: "Pedido",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NombreProducto",
                table: "DetallePedido",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "EventoPedido",
                columns: table => new
                {
                    EventoPedidoId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PedidoId = table.Column<int>(type: "int", nullable: false),
                    EstadoAnterior = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: true),
                    Observacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventoPedido", x => x.EventoPedidoId);
                    table.CheckConstraint("CK_EventoPedido_Estado", "[Estado] IN ('Pendiente', 'En preparación', 'Listo', 'Entregado', 'Cancelado')");
                    table.ForeignKey(
                        name: "FK_EventoPedido_Pedido_PedidoId",
                        column: x => x.PedidoId,
                        principalTable: "Pedido",
                        principalColumn: "PedidoId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EventoPedido_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuario",
                        principalColumn: "UsuarioId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FotoProducto",
                columns: table => new
                {
                    ProductoId = table.Column<int>(type: "int", nullable: false),
                    Datos = table.Column<byte[]>(type: "varbinary(max)", maxLength: 2097152, nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FotoProducto", x => x.ProductoId);
                    table.ForeignKey(
                        name: "FK_FotoProducto_Producto_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Producto",
                        principalColumn: "ProductoId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Producto",
                keyColumn: "ProductoId",
                keyValue: 1,
                column: "FotoVersion",
                value: null);

            migrationBuilder.UpdateData(
                table: "Producto",
                keyColumn: "ProductoId",
                keyValue: 2,
                column: "FotoVersion",
                value: null);

            migrationBuilder.UpdateData(
                table: "Producto",
                keyColumn: "ProductoId",
                keyValue: 3,
                column: "FotoVersion",
                value: null);

            migrationBuilder.CreateIndex(
                name: "IX_Pedido_ClaveRegistro",
                table: "Pedido",
                column: "ClaveRegistro",
                unique: true,
                filter: "[ClaveRegistro] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Pedido_Estado_FechaRegistro",
                table: "Pedido",
                columns: new[] { "Estado", "FechaRegistro" });

            migrationBuilder.CreateIndex(
                name: "IX_CasoPostventa_Estado_FechaApertura",
                table: "CasoPostventa",
                columns: new[] { "Estado", "FechaApertura" });

            migrationBuilder.CreateIndex(
                name: "IX_EventoPedido_PedidoId_Fecha",
                table: "EventoPedido",
                columns: new[] { "PedidoId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_EventoPedido_UsuarioId",
                table: "EventoPedido",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EventoPedido");

            migrationBuilder.DropTable(
                name: "FotoProducto");

            migrationBuilder.DropIndex(
                name: "IX_Pedido_ClaveRegistro",
                table: "Pedido");

            migrationBuilder.DropIndex(
                name: "IX_Pedido_Estado_FechaRegistro",
                table: "Pedido");

            migrationBuilder.DropIndex(
                name: "IX_CasoPostventa_Estado_FechaApertura",
                table: "CasoPostventa");

            migrationBuilder.DropColumn(
                name: "FotoVersion",
                table: "Producto");

            migrationBuilder.DropColumn(
                name: "ClaveRegistro",
                table: "Pedido");

            migrationBuilder.DropColumn(
                name: "NombreProducto",
                table: "DetallePedido");
        }
    }
}

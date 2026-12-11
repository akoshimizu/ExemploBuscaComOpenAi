using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mercado.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SepararCategoriasIniciais : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DECLARE @Origem int;
                IF (SELECT COUNT(*) FROM [Categorias] WHERE [Nome] = N'Carnes e ovos') = 1
                    SELECT @Origem = [Id] FROM [Categorias] WHERE [Nome] = N'Carnes e ovos';

                DECLARE @Produtos TABLE ([Id] int PRIMARY KEY, [Destino] nvarchar(100));
                INSERT INTO @Produtos ([Id], [Destino])
                SELECT p.[Id], s.[Destino]
                FROM [Produtos] p
                INNER JOIN (VALUES
                    (N'Peito de frango', CAST(19.90 AS decimal(12,2)), 18, N'Carnes'),
                    (N'Carne moída', CAST(29.90 AS decimal(12,2)), 12, N'Carnes'),
                    (N'Ovos', CAST(14.90 AS decimal(12,2)), 30, N'Ovos')
                ) AS s([Nome], [Preco], [Estoque], [Destino])
                    ON p.[Nome] = s.[Nome] AND p.[Preco] = s.[Preco] AND p.[QuantidadeEstoque] = s.[Estoque]
                WHERE p.[CategoriaId] = @Origem
                  AND (SELECT COUNT(*) FROM [Produtos] duplicado
                       WHERE duplicado.[CategoriaId] = @Origem AND duplicado.[Nome] = p.[Nome]) = 1;

                INSERT INTO [Categorias] ([Nome])
                SELECT DISTINCT p.[Destino] FROM @Produtos p
                WHERE NOT EXISTS (SELECT 1 FROM [Categorias] c WHERE c.[Nome] = p.[Destino]);

                UPDATE produto SET [CategoriaId] = destino.[Id]
                FROM [Produtos] produto
                INNER JOIN @Produtos identificados ON identificados.[Id] = produto.[Id]
                INNER JOIN [Categorias] destino ON destino.[Nome] = identificados.[Destino]
                WHERE (SELECT COUNT(*) FROM [Categorias] c WHERE c.[Nome] = identificados.[Destino]) = 1;
                """);
        }
            // Os produtos e categorias podem ter sido alterados depois da migration.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}

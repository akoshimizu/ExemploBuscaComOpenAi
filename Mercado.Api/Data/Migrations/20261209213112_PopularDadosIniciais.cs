using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mercado.Api.Data.Migrations;

public partial class PopularDadosIniciais : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF NOT EXISTS (SELECT 1 FROM [Categorias] WITH (UPDLOCK, HOLDLOCK))
               AND NOT EXISTS (SELECT 1 FROM [Produtos] WITH (UPDLOCK, HOLDLOCK))
            BEGIN
                INSERT INTO [Categorias] ([Nome])
                VALUES (N'Frutas e verduras'), (N'Mercearia'), (N'Laticínios'),
                       (N'Bebidas'), (N'Carnes e ovos');

                INSERT INTO [Produtos] ([Nome], [Preco], [QuantidadeEstoque], [CategoriaId])
                SELECT produtos.Nome, produtos.Preco, produtos.Estoque, categorias.Id
                FROM (VALUES
                    (N'Maçã', 4.99, 40, N'Frutas e verduras'),
                    (N'Banana', 5.49, 50, N'Frutas e verduras'),
                    (N'Tomate', 7.90, 30, N'Frutas e verduras'),
                    (N'Alface', 3.50, 20, N'Frutas e verduras'),
                    (N'Arroz', 24.90, 35, N'Mercearia'),
                    (N'Feijão', 8.90, 45, N'Mercearia'),
                    (N'Macarrão', 5.75, 38, N'Mercearia'),
                    (N'Açúcar', 4.89, 42, N'Mercearia'),
                    (N'Óleo de soja', 7.49, 25, N'Mercearia'),
                    (N'Café', 18.90, 27, N'Mercearia'),
                    (N'Leite', 5.29, 60, N'Laticínios'),
                    (N'Queijo muçarela', 16.90, 18, N'Laticínios'),
                    (N'Iogurte', 3.99, 32, N'Laticínios'),
                    (N'Manteiga', 12.50, 15, N'Laticínios'),
                    (N'Água mineral', 2.50, 80, N'Bebidas'),
                    (N'Suco de laranja', 9.90, 22, N'Bebidas'),
                    (N'Refrigerante', 8.49, 24, N'Bebidas'),
                    (N'Peito de frango', 19.90, 18, N'Carnes e ovos'),
                    (N'Carne moída', 29.90, 12, N'Carnes e ovos'),
                    (N'Ovos', 14.90, 30, N'Carnes e ovos')
                ) AS produtos(Nome, Preco, Estoque, Categoria)
                INNER JOIN [Categorias] AS categorias ON categorias.Nome = produtos.Categoria;
            END
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Não excluir dados que podem ter sido alterados após a carga inicial.
    }
}

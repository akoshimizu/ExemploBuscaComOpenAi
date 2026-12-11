# API de mercado

API de estudo em .NET 8 com produtos, categorias e saldo atual de estoque. Utiliza SQL Server e Entity Framework Core.

## Requisitos

- SDK .NET 8 ou posterior com suporte a `net8.0`.
- Uma instância local de SQL Server acessível e permissão para criar o banco e aplicar migrations.

## Configuração e execução

1. Ajuste, se necessário, a string de conexão `ConnectionStrings:Mercado` em `Mercado.Api\appsettings.json` ou configure-a por variável de ambiente. O exemplo usa autenticação integrada do Windows, a instância `(localdb)\MSSQLLocalDB` e o banco `MercadoDb`. Para outra instância local, altere o servidor. Não coloque senhas em arquivos versionados.
2. No PowerShell, na raiz da solução:

   ```powershell
   dotnet restore Mercado.sln
   dotnet run --project Mercado.Api --launch-profile http
   ```

3. Acesse `http://localhost:5207/swagger` para explorar e testar a API. Os exemplos em `Mercado.Api\Mercado.Api.http` também podem ser usados.

Ao iniciar, a API cria o banco caso necessário e aplica as migrations pendentes antes de aceitar requisições. A migration de carga insere 5 categorias e 20 produtos de exemplo somente se ambas as tabelas estiverem vazias; caso alguma já tenha dados, nenhum registro é inserido ou sobrescrito. A carga é aplicada uma única vez: reiniciar a API ou apagar os dados depois não os recria. Reverter essa migration não exclui os registros, pois eles podem ter sido modificados. Caso o banco não esteja acessível ou a conta não tenha permissões suficientes, a inicialização falha.

Uma migration posterior separa os produtos iniciais de "Carnes e ovos" nas categorias "Carnes" e "Ovos". Ela só move produtos que ainda correspondem exatamente aos nomes, preços e estoques da carga inicial e que não tenham duplicatas na categoria original; preserva os demais, assim como a categoria original. Se houver categorias de destino duplicadas, não move produtos para elas. Produtos alterados ou ambíguos precisam ser classificados manualmente usando o CRUD. Reverter a migration não desfaz essa classificação, pois os dados podem ter sido alterados posteriormente.

O exemplo de conexão usa `TrustServerCertificate=True` para facilitar o desenvolvimento local. Em produção, configure um certificado confiável e não use essa opção como substituto da validação de certificado.

## Endpoints

- `GET /api/categorias`, `GET /api/categorias/{id}`, `POST /api/categorias`, `PUT /api/categorias/{id}` e `DELETE /api/categorias/{id}`.
- `GET /api/produtos`, `GET /api/produtos/{id}`, `POST /api/produtos`, `PUT /api/produtos/{id}` e `DELETE /api/produtos/{id}`.

Categoria: `{ "nome": "Hortifruti" }`.

Produto: `{ "nome": "Maçã", "preco": 4.50, "quantidadeEstoque": 20, "categoriaId": 1 }`.

O `PUT` substitui todos os campos informados no exemplo correspondente. O preço deve ser não negativo e ter no máximo duas casas decimais; o estoque é um inteiro não negativo. Produtos exigem uma categoria existente. Excluir uma categoria com produtos retorna `409 Conflict`. Não há histórico de movimentações de estoque nem integração MCP nesta etapa.

## Busca com OpenAI

`POST /api/busca` recebe uma pergunta sobre os produtos, por exemplo:

```json
{ "pergunta": "Quais são as carnes que temos disponíveis?" }
```

A OpenAI recebe a pergunta, os IDs e nomes das categorias atuais e a descrição da função de busca; ela interpreta os critérios, mas não recebe a lista de produtos nem executa SQL. A aplicação valida o ID escolhido e consulta o banco pelo repositório, retornando os produtos reais em `{ "produtos": [{ "id": 1, "nome": "...", "preco": 50.01, "quantidadeEstoque": 10, "categoriaId": 1, "categoria": "..." }] }`. Uma lista vazia significa que não houve correspondências.

São suportados uma categoria, comparação de preço (`>`, `>=`, `<`, `<=`, `=`), somente produtos disponíveis (estoque maior que zero) e produtos com maior quantidade em estoque, inclusive empates. Os critérios podem ser combinados; o maior estoque é calculado entre os produtos já filtrados. Por exemplo: "carnes disponíveis", "produtos com valor acima de 50 reais" e "produtos com maior quantidade em estoque". A OpenAI é orientada a recusar consultas ambíguas, categorias sem correspondência segura e outros tipos de busca; nesses casos, a API retorna `422`. A interpretação pode errar: confira se os resultados correspondem à pergunta e se os produtos estão classificados corretamente.

Não inclua informações sensíveis na pergunta ou nos nomes das categorias. Cada busca usa a API paga da OpenAI; a aplicação solicita que a resposta não seja armazenada pela API (`store: false`).

A URL padrão é `https://api.openai.com/v1/` e o modelo configurável é `gpt-4.1-mini`, definidos em `OpenAI:BaseUrl` e `OpenAI:Model`. Crie uma chave de API e configure-a fora do projeto antes de iniciar a aplicação, por exemplo, na mesma sessão do PowerShell:

```powershell
$env:OpenAI__ApiKey = 'SUA_CHAVE_AQUI'
dotnet run --project Mercado.Api --launch-profile http
```

Não versionar a chave. Sem ela, o CRUD continua funcionando e a busca retorna `503`. Falhas da OpenAI retornam `502` e tempo esgotado retorna `504`. O endpoint não possui autenticação nem limite de uso: mantenha-o apenas em ambiente local de estudo; antes de expô-lo, implemente proteção contra acesso e cobranças indevidas.

## Testes

```powershell
dotnet test Mercado.sln
```

Os testes HTTP usam SQLite em memória para verificar o comportamento e as restrições de relacionamento sem alterar o SQL Server local; nesses testes, a aplicação automática das migrations SQL Server é desativada.

Para executar também os testes de integração de migrations com SQL Server, informe uma string de conexão para uma instância de teste com permissão de criar e excluir bancos. Os testes criam e excluem bancos temporários com nomes únicos:

```powershell
$env:MERCADO_TEST_SQLSERVER = 'Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True'
dotnet test Mercado.sln
Remove-Item Env:\MERCADO_TEST_SQLSERVER
```

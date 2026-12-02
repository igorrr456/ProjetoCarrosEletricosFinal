using System.Data;
using MySql.Data.MySqlClient;
using ProjetoCarros.Interfaces;
using ProjetoCarros.Models;

namespace ProjetoCarros.Repositorio
{
    public class UsuarioRepositorio : IUsuarioRepositorio
    {
        private readonly string _connectionString;

        // ---------------------------------------------------------------
        // ALTERAÇÃO: hash fictício, calculado UMA vez por processo.
        //
        // Motivo: bcrypt leva ~150ms de propósito. No código antigo, o Verify
        // só rodava quando havia linha no banco, então e-mail inexistente
        // respondia em ~2ms e e-mail existente com senha errada em ~150ms.
        // Quem mede o tempo descobre quais contas existem, mesmo com mensagem genérica.
        //
        // Este Verify falso gasta o mesmo tempo no caminho vazio e o resultado é descartado.
        // Precisa ser static (senão roda duas vezes e fica mais lento que o caminho real)
        // e precisa usar o MESMO workFactor dos hashes reais (senão o tempo difere de novo).
        // ---------------------------------------------------------------
        private static readonly string HashFicticio =
            BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString(), workFactor: 11);

        public UsuarioRepositorio(IConfiguration config)
        {
            // O "!" declara que a connection string existe. Se preferir validar:
            // _connectionString = config.GetConnectionString("Conexao")
            //     ?? throw new InvalidOperationException("Connection string 'Conexao' não configurada.");
            _connectionString = config.GetConnectionString("Conexao")!;
        }

        // ---------------------------------------------------------------
        // ALTERAÇÃO: substitui o antigo Validar(login, senha) por dois métodos,
        // porque agora são duas procedures distintas (e-mail e CPF) e porque
        // o retorno em tupla carrega o MOTIVO da falha, não só nulo/token.
        //
        // Substituiu sp_autenticar_usuario por sp_login_usuario.
        // ---------------------------------------------------------------
        public (ResultadoLogin Resultado, Usuario? Usuario) ValidarPorEmail(string email, string senha)
        {
            // ALTERAÇÃO: senha vazia sai antes de tocar no banco.
            // HashPassword("") gera hash válido e Verify("") retorna true depois.
            if (string.IsNullOrWhiteSpace(senha))
                return (ResultadoLogin.CredencialInvalida, null);

            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            using var cmd = new MySqlCommand("sp_login_usuario", conn)
            {
                CommandType = CommandType.StoredProcedure
            };

            // Trim na aplicação porque a procedure compara u.email = p_email sem TRIM,
            // e um espaço acidental no campo derrubava o login.
            cmd.Parameters.AddWithValue("@p_email", email.Trim());

            using var reader = cmd.ExecuteReader();

            // ALTERAÇÃO: guard clause (!Read) em vez de if (Read) { ... } return null.
            // Não muda comportamento, mas cria um único ponto onde o custo falso é pago.
            if (!reader.Read())
            {
                BCrypt.Net.BCrypt.Verify(senha, HashFicticio); // paga o tempo, descarta o resultado
                return (ResultadoLogin.CredencialInvalida, null);
            }

            // Nome da coluna = alias senha_hash definido na procedure.
            // Se o nome não bater, o Dapper/reader falha e o Verify recebe null.
            string senhaBanco = reader.GetString("senha_hash");

            // CORREÇÃO: o sinal estava invertido. Com "if (Verify(...))" o método
            // rejeitava quem acertava a senha e aceitava quem errava.
            if (!BCrypt.Net.BCrypt.Verify(senha, senhaBanco))
                return (ResultadoLogin.CredencialInvalida, null);

            // ALTERAÇÃO: is_funcionario é novo. A procedure devolve 1 quando existe
            // linha em tb_funcionario com o mesmo id_usuario.
            // ORDEM IMPORTA: só depois de validar a senha é seguro revelar que a conta
            // é de funcionário. Se esta checagem viesse antes, qualquer pessoa
            // descobriria quais e-mails pertencem ao quadro digitando endereços.
            // Convert.ToInt64 porque EXISTS no MySQL retorna BIGINT, não bool.
            if (Convert.ToInt64(reader["is_funcionario"]) == 1)
                return (ResultadoLogin.ContaDeFuncionario, null);

            return (ResultadoLogin.Ok, Mapear(reader));
        }

        // ---------------------------------------------------------------
        // ALTERAÇÃO: novo método, para login de funcionário por CPF.
        // Consome sp_login_funcionario.
        // Não tem checagem de is_funcionario porque quem chega aqui já é funcionário.
        // ---------------------------------------------------------------
        public (ResultadoLogin Resultado, Usuario? Usuario) ValidarPorCpf(string cpf, string senha)
        {
            if (string.IsNullOrWhiteSpace(senha))
                return (ResultadoLogin.CredencialInvalida, null);

            // ALTERAÇÃO: normaliza o CPF antes de enviar, aceitando "123.456.789-00"
            // ou "12345678900". A procedure também normaliza do lado da coluna,
            // então a função roda dos dois lados.
            // ATENÇÃO DE PERFORMANCE: normalizar a coluna impede uso de índice.
            // O ideal é gravar o CPF só com dígitos (ou uma coluna cpf_digitos indexada).
            string cpfDigitos = new string(cpf.Where(char.IsDigit).ToArray());

            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            using var cmd = new MySqlCommand("sp_login_funcionario", conn)
            {
                CommandType = CommandType.StoredProcedure
            };

            cmd.Parameters.AddWithValue("@p_cpf", cpfDigitos);

            using var reader = cmd.ExecuteReader();

            if (!reader.Read())
            {
                BCrypt.Net.BCrypt.Verify(senha, HashFicticio); // mesmo custo do caminho feliz
                return (ResultadoLogin.CredencialInvalida, null);
            }

            if (!BCrypt.Net.BCrypt.Verify(senha, reader.GetString("senha_hash")))
                return (ResultadoLogin.CredencialInvalida, null);

            return (ResultadoLogin.Ok, Mapear(reader));
        }

        // ---------------------------------------------------------------
        // SEM ALTERAÇÃO NESTA ENTREGA. Os pontos abaixo continuam abertos:
        // 1. Não trata e-mail duplicado (MySQL erro 1062 sobe como erro 500).
        // 2. Aceita senha vazia.
        // 3. Não devolve o id gerado (LastInsertedId).
        // 4. AddWithValue com Telefone nulo pode lançar ArgumentNullException.
        //    Correção: (object?)usuario.Telefone ?? DBNull.Value
        // 5. Bcrypt trunca em 72 bytes (acento em UTF-8 ocupa 2).
        // ---------------------------------------------------------------
        public void CriarConta(Usuario usuario)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string senhaHash = BCrypt.Net.BCrypt.HashPassword(usuario.Senha);

            using var cmd = new MySqlCommand("sp_cadastrar_usuario", conn);
            cmd.CommandType = System.Data.CommandType.StoredProcedure;

            cmd.Parameters.AddWithValue("@p_nome", usuario.Nome);
            cmd.Parameters.AddWithValue("@p_email", usuario.Email);
            cmd.Parameters.AddWithValue("@p_senha", senhaHash);
            cmd.Parameters.AddWithValue("@p_telefone", usuario.Telefone);

            cmd.ExecuteNonQuery();
        }

        // SEM ALTERAÇÃO. Soft delete via sp_desativar_usuario (ativo = FALSE + deletado_em = NOW()).
        public void DeletarConta(int id)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            using var cmd = new MySqlCommand("sp_desativar_usuario", conn);
            cmd.CommandType = System.Data.CommandType.StoredProcedure;

            cmd.Parameters.AddWithValue("@p_id_usuario", id);

            cmd.ExecuteNonQuery();
        }

        // ---------------------------------------------------------------
        // SEM ALTERAÇÃO NESTA ENTREGA. Dois problemas abertos:
        // 1. Devolve Senha (hash) dentro do objeto Usuario. Se este objeto for
        //    serializado no JSON de perfil, o hash vai para o cliente.
        //    Correção: remover do SELECT, ou [JsonIgnore] na propriedade.
        // 2. return null em método declarado Usuario gera aviso de nulabilidade.
        //    Correção: declarar Usuario? no retorno.
        // ---------------------------------------------------------------
        public Usuario BuscarPorId(int id)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            using var cmd = new MySqlCommand("sp_buscar_usuario", conn);
            cmd.CommandType = System.Data.CommandType.StoredProcedure;

            cmd.Parameters.AddWithValue("@p_id_usuario", id);

            using var reader = cmd.ExecuteReader();

            if (reader.Read())
            {
                return new Usuario
                {
                    Id = Convert.ToInt32(reader["id_usuario"]),
                    Nome = reader["nome"].ToString()!,
                    Email = reader["email"].ToString()!,
                    Senha = reader["senha"].ToString()!,
                    Telefone = reader["telefone"] == DBNull.Value
                        ? null
                        : reader["telefone"].ToString(),
                    Nivel = reader["nivel"].ToString()!
                };
            }

            return null;
        }

        // ---------------------------------------------------------------
        // SEM ALTERAÇÃO NESTA ENTREGA. Bug conhecido:
        // BuscarPorId(usuario.Id).Senha lança NullReferenceException quando o id
        // não existe, e abre uma segunda conexão enquanto a primeira está aberta.
        // Solução: SELECT senha direto na conexão já aberta, ou tratar o nulo.
        // ---------------------------------------------------------------
        public void Atualizar(Usuario usuario, string? novaSenha = null)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            using var cmd = new MySqlCommand("sp_editar_usuario", conn);
            cmd.CommandType = System.Data.CommandType.StoredProcedure;

            string senhaHash = string.IsNullOrWhiteSpace(novaSenha)
                ? BuscarPorId(usuario.Id).Senha
                : BCrypt.Net.BCrypt.HashPassword(novaSenha);

            cmd.Parameters.AddWithValue("@p_id_usuario", usuario.Id);
            cmd.Parameters.AddWithValue("@p_nome", usuario.Nome);
            cmd.Parameters.AddWithValue("@p_email", usuario.Email);
            cmd.Parameters.AddWithValue("@p_senha", senhaHash);
            cmd.Parameters.AddWithValue("@p_telefone", usuario.Telefone);

            cmd.ExecuteNonQuery();
        }

        // ---------------------------------------------------------------
        // ALTERAÇÃO: método novo, mapeia o retorno das DUAS procedures de login.
        // Só funciona porque as procedures devolvem id_usuario, nome, email e nivel
        // com os mesmos nomes de coluna. Se uma delas mudar, quebra aqui.
        // ---------------------------------------------------------------
        private static Usuario Mapear(MySqlDataReader r) => new()
        {
            Id = r.GetInt32("id_usuario"),
            Nome = r.GetString("nome"),
            Email = r.GetString("email"),
            Nivel = r.GetString("nivel")
        };
    }
}
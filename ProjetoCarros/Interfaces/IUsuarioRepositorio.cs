using ProjetoCarros.Models;
using ProjetoCarros.Repositorio;

namespace ProjetoCarros.Interfaces
{
    public interface IUsuarioRepositorio
    {
        // substitui o antigo Validar(login, senha)
        (ResultadoLogin Resultado, Usuario? Usuario) ValidarPorEmail(string email, string senha);
        (ResultadoLogin Resultado, Usuario? Usuario) ValidarPorCpf(string cpf, string senha);

        void CriarConta(Usuario usuario);
        void DeletarConta(int id);
        Usuario BuscarPorId(int id);
        void Atualizar(Usuario usuario, string? novaSenha = null);
    }
}
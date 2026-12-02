namespace ProjetoCarros.Models
{
    /// Resultado do processo de autenticação.
    /// Existe para o controller decidir a resposta sem exceção e sem segunda consulta.
    ///
    /// Ok                  = credencial válida, senha confere e a conta pode entrar por esta rota
    /// CredencialInvalida  = conta inexistente, senha errada ou usuário inativo
    /// ContaDeFuncionario  = senha correta, mas a conta é de funcionário e tentou entrar por e-mail
    public enum ResultadoLogin
    {
        Ok,
        CredencialInvalida,
        ContaDeFuncionario
    }
}
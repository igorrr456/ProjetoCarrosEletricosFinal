using System.ComponentModel.DataAnnotations;

namespace ProjetoCarros.Models
{
    public class LoginFuncionarioViewModel
    {
        [Required(ErrorMessage = "Informe o CPF.")]
        [Display(Name = "CPF")]
        public string Cpf { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe a senha.")]
        [DataType(DataType.Password)]
        public string Senha { get; set; } = string.Empty;
    }
}
using System.ComponentModel.DataAnnotations;

namespace ProjetoCarros.Models
{
    public class AnaliseCreditoViewModel
    {
        public int IdCarro { get; set; }

        // só exibição (sempre recarregado do banco)
        public string NomeCarro { get; set; } = "";
        public string? Marca { get; set; }
        public string? Imagem { get; set; }
        public decimal Preco { get; set; }

        [Required(ErrorMessage = "Informe o CPF")]
        [Cpf(ErrorMessage = "CPF inválido")]
        public string Cpf { get; set; } = "";

        [Required(ErrorMessage = "Informe o telefone")]
        public string Telefone { get; set; } = "";

        [Range(1, 999999999, ErrorMessage = "Informe a renda mensal")]
        public decimal Renda { get; set; }

        [Range(10, 90)]
        public int PercentualEntrada { get; set; } = 20;

        [Range(12, 60)]
        public int Parcelas { get; set; } = 48;

        // resultado
        public string? Status { get; set; }   // Aprovado | Em análise | Recusado
        public string? Motivo { get; set; }
        public decimal ValorEntrada { get; set; }
        public decimal ValorFinanciado { get; set; }
        public decimal ValorParcela { get; set; }
    }

    // Valida CPF pelos dígitos verificadores (aceita com ou sem pontuação)
    [AttributeUsage(AttributeTargets.Property)]
    public class CpfAttribute : ValidationAttribute
    {
        public override bool IsValid(object? value)
        {
            if (value is not string texto) return false;

            var d = new string(texto.Where(char.IsDigit).ToArray());

            // precisa ter 11 dígitos e não pode ser tudo igual (111.111.111-11)
            if (d.Length != 11 || d.Distinct().Count() == 1) return false;

            return Digito(d, 9) == d[9] - '0' && Digito(d, 10) == d[10] - '0';
        }

        private static int Digito(string d, int n)
        {
            int soma = 0;
            for (int i = 0; i < n; i++)
                soma += (d[i] - '0') * (n + 1 - i);

            int r = (soma * 10) % 11;
            return r == 10 ? 0 : r;
        }
    }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace ProjetoCarros.Models
{
    public class Carro
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "O nome é obrigatório")]
        public string Nome { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Selecione uma marca")]
        public int IdMarca { get; set; }

        // Nome da marca para exibição nas Views
        public string? Marca { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Selecione uma categoria")]
        public int IdCategoria { get; set; }

        // Nome da categoria para exibição nas Views
        public string? Categoria { get; set; }

        [Range(1900, 2100, ErrorMessage = "Informe um ano válido")]
        public int Ano { get; set; }

        public string? Descricao { get; set; }

        public string? Imagem { get; set; }

        [Range(0.01, 999999999, ErrorMessage = "Informe um preço válido")]
        public decimal Preco { get; set; }

        public DateTime DataCadastro { get; set; }

        // Fotos extras do carrossel (preenchidas pelo repositório)
        [ValidateNever]
        public List<string> Imagens { get; set; } = new();
    }
}
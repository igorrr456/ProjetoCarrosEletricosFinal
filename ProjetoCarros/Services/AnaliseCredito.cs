namespace ProjetoCarros.Services
{
    public static class AnaliseCredito
    {
        const double Taxa = 0.0199; // 1,99% ao mês (igual ao comprar.js)

        public static decimal CalcularParcela(decimal financiado, int n)
        {
            double p = (double)financiado * Taxa / (1 - Math.Pow(1 + Taxa, -n));
            return Math.Round((decimal)p, 2);
        }

        public static (string status, string motivo) Avaliar(decimal parcela, decimal renda, int percentualEntrada)
        {
            if (percentualEntrada < 20)
                return ("Recusado", "Entrada mínima de 20% do valor do veículo.");

            decimal comprometimento = parcela / renda;

            if (comprometimento <= 0.30m)
                return ("Aprovado", "Parcela dentro de 30% da sua renda.");
            if (comprometimento <= 0.40m)
                return ("Em análise", "Parcela entre 30% e 40% da renda. Um consultor vai avaliar o seu caso.");
            return ("Recusado", "Parcela acima de 40% da renda. Tente aumentar a entrada ou o nº de parcelas.");
        }
    }
}

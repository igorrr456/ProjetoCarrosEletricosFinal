using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjetoCarros.Interfaces;
using ProjetoCarros.Models;
using ProjetoCarros.Services;

namespace ProjetoCarros.Controllers
{
    public class CarrosController : Controller
    {
        private readonly ICarroRepositorio _carroRepositorio;
        private readonly ICompraRepositorio _compraRepositorio;

        public CarrosController(ICarroRepositorio carroRepositorio, ICompraRepositorio compraRepositorio)
        {
            _carroRepositorio = carroRepositorio;
            _compraRepositorio = compraRepositorio;
        }

        //paginas publicas 
        public IActionResult Index()
        {
            var carros = _carroRepositorio.ListarTodos();
            return View(carros); //passa a lista para a view
        }
        public IActionResult CarrosHibridos()
        {
            var hibridos = _carroRepositorio.ListarHibridos();
            return View(hibridos);
        }
        public IActionResult CarrosEletricos()
        {
            var eletricos = _carroRepositorio.ListarEletricos();
            return View(eletricos);
        }

        // Página de detalhes de um carro (pública)
        // Acesso: /Carros/Detalhes/3
        public IActionResult Detalhes(int id)
        {
            var carro = _carroRepositorio.BuscarPorId(id);
            if (carro == null) return NotFound();

            // outros carros da mesma marca (máx. 3)
            ViewBag.Relacionados = _carroRepositorio.ListarTodos()
                .Where(c => c.IdMarca == carro.IdMarca && c.Id != carro.Id)
                .Take(3)
                .ToList();

            return View(carro);
        }

        //Area que apenas os adms vão poder gerenciar
        [Authorize]
        public IActionResult Gerenciar()
        {
            //verifica manualmente se é adm 
            if (User.FindFirst("Nivel")?.Value != "Admin")
                return RedirectToAction("AcessoNegado");

            var carros = _carroRepositorio.ListarTodos();
            return View(carros);
        }

        [Authorize]
        [HttpGet]
        public IActionResult Criar() => View();

        [Authorize]
        [HttpPost]
        public IActionResult Criar(Carro model, IFormFile? imagem)
        {
            if (User.FindFirst("Nivel")?.Value != "Admin")
                return RedirectToAction("AcessoNegado");

            if (!ModelState.IsValid)
                return View(model);

            _carroRepositorio.Criar(model, imagem);

            TempData["Sucesso"] = "Carro cadastrado com sucesso!";
            return RedirectToAction("Gerenciar");
        }

        [Authorize]
        [HttpGet]
        public IActionResult Editar(int id)
        {
            if (User.FindFirst("Nivel")?.Value != "Admin")
                return RedirectToAction("AcessoNegado");

            var carro = _carroRepositorio.BuscarPorId(id);

            if (carro == null)
                return NotFound();

            return View(carro);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Editar(Carro model, IFormFile? imagem)
        {
            if (User.FindFirst("Nivel")?.Value != "Admin")
                return RedirectToAction("AcessoNegado");

            ModelState.Remove("Imagem");

            if (!ModelState.IsValid)
                return View(model);

            _carroRepositorio.Editar(model, imagem);
            TempData["Sucesso"] = "Carro atualizado com sucesso!";
            return RedirectToAction("Gerenciar");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Deletar(int id)
        {
            if (User.FindFirst("Nivel")?.Value != "Admin")
                return RedirectToAction("AcessoNegado");

            _carroRepositorio.Deletar(id);
            TempData["Sucesso"] = "Carro Removido.";
            return RedirectToAction("Gerenciar");
        }

        public IActionResult AcessoNegado() => View();

        public IActionResult TodosModelos()
        {
            var carros = _carroRepositorio.ListarTodos();
            return View(carros);
        }
        public IActionResult Novos()
        {
            return View();
        }
        public IActionResult SemiNovos()
        {
            return View();
        }

        // ===================== COMPRA =====================

        // Passo 1: formulário em etapas (GET).
        // Se não estiver logado, o [Authorize] manda pro login e volta pra cá (ReturnUrl).
        // Acesso: /Carros/Comprar/3
        [Authorize]
        [HttpGet]
        public IActionResult Comprar(int id)
        {
            var carro = _carroRepositorio.BuscarPorId(id);
            if (carro == null) return NotFound();

            var model = new AnaliseCreditoViewModel { IdCarro = carro.Id };
            PreencherCarro(model, carro);
            return View(model);
        }

        // Passo 2: recebe os dados, faz a análise de crédito (simulada) e mostra o resultado.
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Comprar(AnaliseCreditoViewModel model)
        {
            // preço SEMPRE do banco, nunca do formulário
            var carro = _carroRepositorio.BuscarPorId(model.IdCarro);
            if (carro == null) return NotFound();
            PreencherCarro(model, carro);

            if (!ModelState.IsValid) return View(model);

            model.ValorEntrada = Math.Round(carro.Preco * model.PercentualEntrada / 100m, 2);
            model.ValorFinanciado = carro.Preco - model.ValorEntrada;
            model.ValorParcela = AnaliseCredito.CalcularParcela(model.ValorFinanciado, model.Parcelas);

            var (status, motivo) = AnaliseCredito.Avaliar(model.ValorParcela, model.Renda, model.PercentualEntrada);
            model.Status = status;
            model.Motivo = motivo;

            return View("ResultadoCredito", model);
        }

        // Passo 3: confirma a compra (só aparece o botão quando a análise é "Aprovado").
        // Antigo "Comprar" POST, renomeado.
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ConfirmarCompra(int id)
        {
            var usuarioIdClaim = User.FindFirst("UsuarioId");
            if (usuarioIdClaim == null) return RedirectToAction("Logar", "Usuario");

            var carro = _carroRepositorio.BuscarPorId(id);
            if (carro == null) return NotFound();

            //calcula 3 dias uteis a partir de hoje
            DateTime dataRetirada = DateTime.Today;
            int diasAdicionados = 0;
            while (diasAdicionados < 3)
            {
                dataRetirada = dataRetirada.AddDays(1);
                if (dataRetirada.DayOfWeek != DayOfWeek.Saturday && dataRetirada.DayOfWeek != DayOfWeek.Sunday)
                {
                    diasAdicionados++;
                }
            }

            var compra = new Compra
            {
                IdUsuario = int.Parse(usuarioIdClaim.Value),
                IdCarro = carro.Id,
                NomeCliente = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? "Cliente",
                NomeCarro = carro.Nome,
                Categoria = carro.Categoria,
                Imagem = carro.Imagem,
                Valor = carro.Preco,
                DataRetirada = dataRetirada
            };

            var compraCriada = _compraRepositorio.Criar(compra);
            return RedirectToAction("Comprovante", new { id = compraCriada.Id });
        }

        [Authorize]
        public IActionResult Comprovante(int id)
        {
            var compra = _compraRepositorio.BuscarPorId(id);
            if (compra == null) return NotFound();

            //Garante que so o proprio comprador veja o comprovante
            var usuarioIdClaim = User.FindFirst("UsuarioId");
            if (usuarioIdClaim == null || compra.IdUsuario != int.Parse(usuarioIdClaim.Value))
                return RedirectToAction("AcessoNegado");

            return View(compra);
        }

        // Copia os dados do carro (vindos do banco) pro ViewModel de exibição
        private static void PreencherCarro(AnaliseCreditoViewModel m, Carro c)
        {
            m.NomeCarro = c.Nome;
            m.Marca = c.Marca;
            m.Imagem = c.Imagem;
            m.Preco = c.Preco;
        }
    }
}
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ProjetoCarros.Interfaces;
using ProjetoCarros.Models;

namespace ProjetoCarros.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ICarroRepositorio _carroRepositorio;

        public HomeController(ILogger<HomeController> logger, ICarroRepositorio carroRepositorio)
        {
            _logger = logger;
            _carroRepositorio = carroRepositorio;
        }

        public IActionResult Index()
        {
            // os 2 elétricos e os 2 híbridos mais recentes
            ViewBag.Eletricos = _carroRepositorio.ListarEletricos()
                .OrderByDescending(c => c.DataCadastro).Take(2).ToList();

            ViewBag.Hibridos = _carroRepositorio.ListarHibridos()
                .OrderByDescending(c => c.DataCadastro).Take(2).ToList();

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using ProjetoCarros.Interfaces;
using ProjetoCarros.Models;
using ProjetoCarros.Repositorio;
using System.Security.Claims;
// ALTERAÇÃO: saíram "using ProjetoCarros.Repositorio" e "using System.Reflection.Metadata.Ecma335".
// O primeiro porque o enum ResultadoLogin migrou para Models (evita dependência circular
// Repositorio <-> Interfaces). O segundo porque não tinha uso nenhum no arquivo.

namespace ProjetoCarros.Controllers
{
    public class UsuarioController : Controller
    {
        private readonly IUsuarioRepositorio _usuarioRepositorio;

        public UsuarioController(IUsuarioRepositorio usuarioRepositorio)
        {
            _usuarioRepositorio = usuarioRepositorio;
        }

        // =========================================================
        // LOGIN POR E-MAIL (usuário comum)
        // =========================================================
        [HttpGet]
        public IActionResult Logar() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logar(Usuario model)
        {
            if (!ModelState.IsValid) return View(model);

            // ALTERAÇÃO: antes era "_usuarioRepositorio.Validar(model.Email, model.Senha)"
            // e devolvia Usuario ou null. Agora devolve uma tupla com o MOTIVO da falha,
            // porque o repositório consome duas procedures distintas (e-mail e CPF).
            var (resultado, usuario) = _usuarioRepositorio.ValidarPorEmail(model.Email, model.Senha);

            if (resultado == ResultadoLogin.Ok)
            {
                // ALTERAÇÃO: a montagem das claims saiu daqui e virou EntrarAsync().
                // Antes esse bloco de 10 linhas aparecia em três lugares (Logar,
                // LogarAjax e EditarPerfil); esquecer um deles gerava cookie incompleto.
                await EntrarAsync(usuario!);
                return RedirectToAction("Index", "Home");
            }

            // ALTERAÇÃO: branch nova. Antes, funcionário digitando e-mail recebia
            // "e-mail ou senha inválidos" e ficava sem pista do motivo real.
            // SEGURANÇA: esta mensagem só aparece DEPOIS de a senha ser validada
            // (o repositório só retorna ContaDeFuncionario nesse caso). Se ela viesse
            // antes, a tela viraria um verificador de quem é funcionário da empresa:
            // bastaria digitar e-mails candidatos para descobrir quais estão no quadro.
            if (resultado == ResultadoLogin.ContaDeFuncionario)
            {
                ModelState.AddModelError("", "Esta conta é de funcionário. Use o acesso por CPF.");
                return View(model);
            }

            // Mesma mensagem para e-mail inexistente e senha errada.
            // Junto com o hash fictício do repositório, isso fecha a enumeração
            // de usuários tanto por texto quanto por tempo de resposta.
            ModelState.AddModelError("", "E-mail ou senha inválidos.");
            return View(model);
        }

        // =========================================================
        // LOGIN POR CPF (funcionário)
        // =========================================================
        // ALTERAÇÃO: action inteira nova. A procedure sp_login_funcionario existia
        // no banco e não tinha porta de entrada na aplicação — funcionário não
        // conseguia autenticar por nenhum caminho.
        [HttpGet]
        public IActionResult LogarFuncionario() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LogarFuncionario(LoginFuncionarioViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            // Usa ValidarPorCpf, que consome sp_login_funcionario.
            // O CPF é normalizado no repositório (só dígitos) antes de ir ao banco.
            var (resultado, usuario) = _usuarioRepositorio.ValidarPorCpf(model.Cpf, model.Senha);

            if (resultado == ResultadoLogin.Ok)
            {
                await EntrarAsync(usuario!);
                return RedirectToAction("Index", "Home");
            }

            // Sem branch de ContaDeFuncionario: nesta rota o resultado nunca assume
            // esse valor, porque quem chega aqui já é funcionário por definição.
            ModelState.AddModelError("", "CPF ou senha inválidos.");
            return View(model);
        }

        // =========================================================
        // LOGIN VIA AJAX (passo 2 do agendamento de test-drive)
        // =========================================================
        [HttpPost]
        public async Task<IActionResult> LogarAjax([FromBody] Usuario model)
        {
            if (model == null ||
                string.IsNullOrWhiteSpace(model.Email) ||
                string.IsNullOrWhiteSpace(model.Senha))
            {
                return Json(new { sucesso = false, mensagem = "Preencha e-mail e senha." });
            }

            // ALTERAÇÃO: trocou o Validar antigo pela tupla. Sem isso o arquivo
            // não compilaria depois da mudança da interface.
            var (resultado, usuario) = _usuarioRepositorio.ValidarPorEmail(model.Email, model.Senha);

            // ALTERAÇÃO: aviso de funcionário incluído também neste fluxo.
            // No agendamento de test-drive, sem essa mensagem o usuário ficava
            // tentando senha sem entender por que o login falhava sempre.
            if (resultado == ResultadoLogin.ContaDeFuncionario)
                return Json(new { sucesso = false, mensagem = "Esta conta é de funcionário. Use o acesso por CPF." });

            if (resultado != ResultadoLogin.Ok)
                return Json(new { sucesso = false, mensagem = "E-mail ou senha inválidos." });

            await EntrarAsync(usuario!);
            return Json(new { sucesso = true, nome = usuario!.Nome });
        }

        // =========================================================
        // CADASTRO
        // =========================================================
        [HttpGet]
        public IActionResult CriarConta() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CriarConta(Usuario model)
        {
            if (!ModelState.IsValid) return View(model);

            // ALTERAÇÃO: try/catch novo. O campo email é UNIQUE no banco, então
            // o segundo cadastro com o mesmo endereço lançava MySqlException 1062
            // e subia como erro 500. O repositório converte para InvalidOperationException
            // e aqui ela vira erro de validação no campo, com mensagem na tela.
            try
            {
                _usuarioRepositorio.CriarConta(model);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("Email", ex.Message);
                return View(model);
            }

            return RedirectToAction("Logar");
        }

        // =========================================================
        // SESSÃO
        // =========================================================
        // PENDÊNCIA CONHECIDA, não alterada: este é um GET que desloga.
        // Qualquer site externo consegue deslogar seu usuário com um <img src>.
        // O certo é [HttpPost] + antiforgery e um formulário no lugar do link.
        public async Task<IActionResult> Sair()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        // =========================================================
        // EXCLUSÃO DE CONTA
        // =========================================================
        [HttpGet]
        public IActionResult DeletarConta()
        {
            // ALTERAÇÃO: guard clause nova. Antes o GET devolvia a view direto,
            // então usuário sem sessão via o formulário de exclusão e só quebrava no POST.
            var usuarioId = ObterUsuarioId();
            if (usuarioId is null) return RedirectToAction("Logar");

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletarConta(ConfirmarExclusaoViewModel model)
        {
            // ALTERAÇÃO: substituiu o par "var claim = User.FindFirst(...); if (claim == null)"
            // repetido em duas actions por ObterUsuarioId().
            var usuarioId = ObterUsuarioId();
            if (usuarioId is null) return RedirectToAction("Logar");

            var usuario = _usuarioRepositorio.BuscarPorId(usuarioId.Value);
            if (usuario == null) return RedirectToAction("Logar");

            // ATENÇÃO: esta linha depende de BuscarPorId continuar devolvendo o hash
            // na propriedade Senha. Se você remover esse campo do SELECT para não
            // expor o hash no JSON de perfil, troque por um método do repositório
            // VerificarSenha(id, senha) que faça SELECT apenas da coluna senha.
            if (!BCrypt.Net.BCrypt.Verify(model.Senha, usuario.Senha))
            {
                ModelState.AddModelError("", "Senha incorreta.");
                return View(model);
            }

            _usuarioRepositorio.DeletarConta(usuarioId.Value);
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Logar");
        }

        // =========================================================
        // ÁREA DO USUÁRIO
        // =========================================================
        public IActionResult Index() => View();

        public IActionResult Configuracoes()
        {
            // ALTERAÇÃO: antes era "int.Parse(User.FindFirst("UsuarioId").Value)".
            // Com o cookie expirado, FindFirst devolve null e o .Value estourava
            // NullReferenceException — erro 500 em vez de redirecionar ao login.
            var usuarioId = ObterUsuarioId();
            if (usuarioId is null) return RedirectToAction("Logar");

            var usuario = _usuarioRepositorio.BuscarPorId(usuarioId.Value);
            if (usuario == null) return RedirectToAction("Logar");

            return View(usuario);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarPerfil(Usuario usuario, string? novaSenha)
        {
            var usuarioId = ObterUsuarioId();
            if (usuarioId is null) return RedirectToAction("Logar");

            // ALTERAÇÃO DE SEGURANÇA: o id vem da sessão, nunca do formulário.
            // Antes o campo oculto do form definia qual perfil seria editado,
            // então um usuário logado trocava o valor e editava o perfil de outro.
            usuario.Id = usuarioId.Value;

            // ALTERAÇÃO DE SEGURANÇA: o Nivel também vinha do formulário.
            // Sem esta linha, qualquer pessoa se promovia a Admin editando
            // o próprio perfil e injetando Nivel=Admin no POST.
            var atual = _usuarioRepositorio.BuscarPorId(usuario.Id);
            usuario.Nivel = atual?.Nivel ?? "Usuario";

            _usuarioRepositorio.Atualizar(usuario, novaSenha);

            var usuarioAtualizado = _usuarioRepositorio.BuscarPorId(usuario.Id);
            if (usuarioAtualizado == null) return RedirectToAction("Logar");

            // Refaz o cookie com os dados novos, senão o claim Name continua
            // com o nome antigo até a sessão expirar.
            // ALTERAÇÃO: as claims saíram daqui e viraram EntrarAsync().
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await EntrarAsync(usuarioAtualizado);

            return RedirectToAction("Configuracoes");
        }

        // =========================================================
        // APOIO
        // =========================================================
        // ALTERAÇÃO: método novo. Concentra a criação do cookie, que antes era
        // copiada em Logar, LogarAjax e EditarPerfil (cerca de 10 linhas cada).
        // Uma mudança futura no formato do cookie agora exige editar um só lugar.
        private async Task EntrarAsync(Usuario usuario)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, usuario.Nome),
                new Claim(ClaimTypes.Email, usuario.Email),
                new Claim("Nivel", usuario.Nivel),
                new Claim("UsuarioId", usuario.Id.ToString())
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = false });
        }

        // ALTERAÇÃO: método novo. Substitui o acesso direto a
        // User.FindFirst("UsuarioId").Value, que não tratava claim ausente
        // nem valor não numérico (cookie adulterado ou de versão antiga).
        private int? ObterUsuarioId()
        {
            var claim = User.FindFirst("UsuarioId");
            if (claim == null) return null;

            return int.TryParse(claim.Value, out var id) ? id : null;
        }
    }
}
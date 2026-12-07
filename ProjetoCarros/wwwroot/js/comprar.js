(function () {
    "use strict";

    const form = document.getElementById("cmp");
    if (!form) return;

    const PRECO = parseFloat(form.dataset.preco);
    const TAXA = 0.0199; // mesma taxa da tela de financiamento e do C#

    const bodyEl = document.getElementById("cmpBody");
    const backBtn = document.getElementById("cmpBack");
    const countEl = document.getElementById("cmpCount");
    const prog = document.getElementById("cmpProg");

    const BRL = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });
    const money = n => BRL.format(n);

    const state = { cpf: "", telefone: "", renda: "", entrada: 20, parcelas: 48 };
    let idx = 0;
    let timer = null;

    // ---------- cálculos (só prévia; quem decide é o servidor) ----------
    const valorEntrada = pct => PRECO * pct / 100;
    const financiado = pct => PRECO - valorEntrada(pct);
    const parcela = (pct, n) => (financiado(pct) * TAXA) / (1 - Math.pow(1 + TAXA, -n));

    // ---------- máscaras ----------
    const soDigitos = s => s.replace(/\D/g, "");
    function maskCpf(v) {
        v = soDigitos(v).slice(0, 11);
        return v.replace(/(\d{3})(\d)/, "$1.$2").replace(/(\d{3})(\d)/, "$1.$2").replace(/(\d{3})(\d{1,2})$/, "$1-$2");
    }
    function maskTel(v) {
        v = soDigitos(v).slice(0, 11);
        if (v.length <= 2) return v;
        if (v.length <= 6) return `(${v.slice(0, 2)}) ${v.slice(2)}`;
        if (v.length <= 10) return `(${v.slice(0, 2)}) ${v.slice(2, 6)}-${v.slice(6)}`;
        return `(${v.slice(0, 2)}) ${v.slice(2, 7)}-${v.slice(7)}`;
    }

    // Valida CPF pelos dígitos verificadores (mesma regra do C#)
    function cpfValido(cpf) {
        const d = soDigitos(cpf);
        if (d.length !== 11 || /^(\d)\1{10}$/.test(d)) return false; // rejeita 111.111.111-11 etc.
        const digito = n => {
            let soma = 0;
            for (let i = 0; i < n; i++) soma += Number(d[i]) * (n + 1 - i);
            const r = (soma * 10) % 11;
            return r === 10 ? 0 : r;
        };
        return digito(9) === Number(d[9]) && digito(10) === Number(d[10]);
    }

    // ---------- etapas ----------
    const steps = [
        {
            id: "dados",
            titulo: "Vamos começar pelos seus dados",
            dica: "Seus dados são usados apenas para a simulação de crédito e não ficam salvos.",
            tipo: "campos"
        },
        {
            id: "renda",
            titulo: "Qual é a sua renda mensal?",
            dica: "A parcela do financiamento não pode comprometer mais de 30% dela.",
            tipo: "renda"
        },
        {
            id: "entrada",
            titulo: "Quanto você quer dar de entrada?",
            dica: "A entrada mínima é de 20% do valor do veículo.",
            tipo: "opcoes",
            opcoes: [20, 30, 40, 50].map(p => ({
                valor: p,
                rotulo: p + "%",
                extra: () => money(valorEntrada(p))
            })),
            atual: () => state.entrada,
            salvar: v => { state.entrada = v; }
        },
        {
            id: "parcelas",
            titulo: "Em quantas parcelas?",
            dica: "Quanto mais parcelas, menor o valor mensal (e mais juros no total).",
            tipo: "opcoes",
            opcoes: [12, 24, 36, 48, 60].map(n => ({
                valor: n,
                rotulo: n + "x",
                extra: () => money(parcela(state.entrada, n)) + "/mês"
            })),
            atual: () => state.parcelas,
            salvar: v => { state.parcelas = v; }
        },
        { id: "resumo", titulo: "Confere se está tudo certo", tipo: "resumo" }
    ];

    // ---------- helpers de UI ----------
    function atualizarLive() {
        const e = document.getElementById("liveEntrada");
        const f = document.getElementById("liveFinanciado");
        const p = document.getElementById("liveParcela");
        e.textContent = money(valorEntrada(state.entrada));
        f.textContent = money(financiado(state.entrada));
        p.textContent = money(parcela(state.entrada, state.parcelas)) + " (" + state.parcelas + "x)";
    }

    function erro(msg) {
        let el = bodyEl.querySelector(".cmp-erro");
        if (!el) {
            el = document.createElement("p");
            el.className = "cmp-erro";
            el.setAttribute("role", "alert");
            const acao = bodyEl.querySelector(".cmp-acoes");
            bodyEl.insertBefore(el, acao);
        }
        el.textContent = msg;
    }

    // ---------- renderização das etapas ----------
    function htmlCampos(step) {
        return `<h2 class="cmp-q" tabindex="-1">${step.titulo}</h2>
            <p class="cmp-dica">${step.dica}</p>
            <div class="cmp-campo">
                <label for="fCpf">CPF</label>
                <input id="fCpf" inputmode="numeric" placeholder="000.000.000-00" autocomplete="off" value="${state.cpf}" />
            </div>
            <div class="cmp-campo">
                <label for="fTel">Telefone</label>
                <input id="fTel" inputmode="tel" placeholder="(11) 90000-0000" autocomplete="off" value="${state.telefone}" />
            </div>
            <div class="cmp-acoes"><button type="button" class="cmp-btn" data-next>Continuar <i class="bi bi-arrow-right"></i></button></div>`;
    }

    function htmlRenda(step) {
        return `<h2 class="cmp-q" tabindex="-1">${step.titulo}</h2>
            <p class="cmp-dica">${step.dica}</p>
            <div class="cmp-campo">
                <label for="fRenda">Renda mensal (R$)</label>
                <input id="fRenda" type="number" min="1" step="1" inputmode="numeric" placeholder="Ex: 8000" value="${state.renda}" />
            </div>
            <div class="cmp-acoes"><button type="button" class="cmp-btn" data-next>Continuar <i class="bi bi-arrow-right"></i></button></div>`;
    }

    function htmlOpcoes(step) {
        const atual = step.atual();
        const opts = step.opcoes.map(o => `
            <button type="button" class="cmp-opt" role="radio" aria-checked="${o.valor === atual}" data-valor="${o.valor}">
                <span class="cmp-opt-rot">${o.rotulo}</span>
                <span class="cmp-opt-extra">${o.extra()}</span>
            </button>`).join("");
        return `<h2 class="cmp-q" tabindex="-1">${step.titulo}</h2>
            <p class="cmp-dica">${step.dica}</p>
            <div class="cmp-opts" role="radiogroup" aria-label="${step.titulo}">${opts}</div>`;
    }

    function htmlResumo(step) {
        const p = parcela(state.entrada, state.parcelas);
        const renda = parseFloat(state.renda) || 0;
        const pctRenda = renda ? (p / renda) * 100 : 0;
        return `<h2 class="cmp-q" tabindex="-1">${step.titulo}</h2>
            <dl class="cmp-sum">
                <div><dt>CPF</dt><dd>${state.cpf}</dd></div>
                <div><dt>Telefone</dt><dd>${state.telefone}</dd></div>
                <div><dt>Renda mensal</dt><dd>${money(renda)}</dd></div>
                <div><dt>Entrada (${state.entrada}%)</dt><dd>${money(valorEntrada(state.entrada))}</dd></div>
                <div><dt>Parcelas</dt><dd>${state.parcelas}x de ${money(p)}</dd></div>
                <div class="destaque"><dt>Compromete da renda</dt><dd>${pctRenda.toFixed(1).replace(".", ",")}%</dd></div>
            </dl>
            <p class="cmp-dica">O resultado oficial sai na próxima tela, depois da análise de crédito.</p>
            <div class="cmp-acoes"><button type="submit" class="cmp-btn" id="btnEnviar">Analisar crédito <i class="bi bi-arrow-right"></i></button></div>`;
    }

    function render() {
        const step = steps[idx];
        backBtn.style.visibility = idx === 0 ? "hidden" : "visible";
        countEl.innerHTML = `<b>${idx + 1}</b>/${steps.length}`;
        prog.style.width = ((idx + 1) / steps.length) * 100 + "%";
        atualizarLive();

        const html = { campos: htmlCampos, renda: htmlRenda, opcoes: htmlOpcoes, resumo: htmlResumo }[step.tipo](step);
        bodyEl.innerHTML = html;

        // máscaras
        const cpf = document.getElementById("fCpf");
        const tel = document.getElementById("fTel");
        if (cpf) cpf.addEventListener("input", () => { cpf.value = maskCpf(cpf.value); });
        if (tel) tel.addEventListener("input", () => { tel.value = maskTel(tel.value); });

        const primeiro = bodyEl.querySelector("input") || bodyEl.querySelector("h2");
        if (primeiro) primeiro.focus({ preventScroll: true });
    }

    // ---------- validação por etapa ----------
    function validar() {
        const step = steps[idx];
        if (step.tipo === "campos") {
            const cpf = document.getElementById("fCpf").value;
            const tel = document.getElementById("fTel").value;
            if (!cpfValido(cpf)) return erro("CPF inválido. Confira os números."), false;
            if (soDigitos(tel).length < 10) return erro("Informe um telefone com DDD."), false;
            state.cpf = cpf;
            state.telefone = tel;
        }
        if (step.tipo === "renda") {
            const r = parseFloat(document.getElementById("fRenda").value);
            if (!r || r <= 0) return erro("Informe sua renda mensal."), false;
            state.renda = Math.round(r); // inteiro: evita problema de vírgula/ponto no binding do ASP.NET
        }
        return true;
    }

    function next() {
        clearTimeout(timer);
        if (!validar()) return;
        if (idx < steps.length - 1) { idx++; render(); }
    }
    function back() {
        clearTimeout(timer);
        if (idx > 0) { idx--; render(); }
    }

    function escolher(valor) {
        const step = steps[idx];
        step.salvar(valor);
        bodyEl.querySelectorAll(".cmp-opt").forEach(b =>
            b.setAttribute("aria-checked", String(Number(b.dataset.valor) === valor)));
        atualizarLive();
        clearTimeout(timer);
        timer = setTimeout(next, 250);
    }

    // ---------- eventos ----------
    backBtn.addEventListener("click", back);

    bodyEl.addEventListener("click", e => {
        const o = e.target.closest(".cmp-opt");
        if (o) return escolher(Number(o.dataset.valor));
        if (e.target.closest("[data-next]")) return next();
    });

    // Enter nos inputs avança em vez de enviar o formulário
    form.addEventListener("keydown", e => {
        if (e.key === "Enter" && e.target.tagName === "INPUT") {
            e.preventDefault();
            next();
        }
    });

    form.addEventListener("submit", e => {
        if (idx !== steps.length - 1) { e.preventDefault(); return; }
        document.getElementById("hCpf").value = state.cpf;
        document.getElementById("hTelefone").value = state.telefone;
        document.getElementById("hRenda").value = state.renda;
        document.getElementById("hEntrada").value = state.entrada;
        document.getElementById("hParcelas").value = state.parcelas;
        const btn = document.getElementById("btnEnviar");
        if (btn) { btn.disabled = true; btn.textContent = "Analisando..."; }
    });

    render();
})();
(function () {
    "use strict";

    var diasSemana = ["Domingo", "Segunda-feira", "Terça-feira", "Quarta-feira", "Quinta-feira", "Sexta-feira", "Sábado"];

    var horariosDisponiveis = [
        "08:00", "08:30", "09:00", "09:30", "10:00", "10:30", "11:00", "11:30",
        "13:30", "14:00", "14:30", "15:00", "15:30"
    ];

    var STORAGE_KEY = "agendamentoPendente";

    // Dados que a view manda (logado, nome, url do login)
    var root = document.getElementById("agendar");
    var usuario = {
        logado: root.dataset.logado === "true",
        nome: root.dataset.nome || "",
        loginUrl: root.dataset.loginUrl
    };

    var estado = {
        dataSelecionada: null,   // objeto Date
        horarioSelecionado: null // string "08:00"
    };

    var datesScroll = document.getElementById("datesScroll");
    var horariosGrid = document.getElementById("horariosGrid");
    var btnStep1Next = document.getElementById("btnStep1Next");

    function pad(n) { return n < 10 ? "0" + n : "" + n; }

    function formatarData(date) {
        return pad(date.getDate()) + "/" + pad(date.getMonth() + 1) + "/" + date.getFullYear();
    }

    function dataPorExtenso(date) {
        return diasSemana[date.getDay()] + ", " + formatarData(date);
    }

    // sessionStorage pode falhar (aba anônima etc.), então tudo com try/catch
    function salvarPendente(dados) {
        try { sessionStorage.setItem(STORAGE_KEY, JSON.stringify(dados)); } catch (e) { }
    }

    function lerPendente() {
        try { return JSON.parse(sessionStorage.getItem(STORAGE_KEY)); } catch (e) { return null; }
    }

    function limparPendente() {
        try { sessionStorage.removeItem(STORAGE_KEY); } catch (e) { }
    }

    function gerarDatas() {
        datesScroll.innerHTML = "";
        datesScroll.scrollLeft = 0;
        var hoje = new Date();

        for (var i = 0; i < 14; i++) {
            var d = new Date(hoje);
            d.setDate(hoje.getDate() + i);

            var card = document.createElement("div");
            card.className = "ag-date-card";
            card.dataset.iso = d.toISOString();
            card.dataset.data = formatarData(d);

            card.innerHTML =
                '<div class="ag-date-dia">' + diasSemana[d.getDay()] + '</div>' +
                '<div class="ag-date-data">' + formatarData(d) + '</div>';

            card.addEventListener("click", function () {
                document.querySelectorAll(".ag-date-card").forEach(function (c) { c.classList.remove("selected"); });
                this.classList.add("selected");
                estado.dataSelecionada = new Date(this.dataset.iso);
                estado.horarioSelecionado = null;
                document.querySelectorAll(".ag-horario-btn").forEach(function (b) { b.classList.remove("selected"); });
                checarHabilitarProximo();
            });

            datesScroll.appendChild(card);
        }
    }

    function gerarHorarios() {
        horariosGrid.innerHTML = "";
        horariosDisponiveis.forEach(function (h) {
            var btn = document.createElement("button");
            btn.type = "button";
            btn.className = "ag-horario-btn";
            btn.textContent = h;
            btn.dataset.horario = h;

            btn.addEventListener("click", function () {
                document.querySelectorAll(".ag-horario-btn").forEach(function (b) { b.classList.remove("selected"); });
                this.classList.add("selected");
                estado.horarioSelecionado = h;
                checarHabilitarProximo();
            });

            horariosGrid.appendChild(btn);
        });
    }

    function checarHabilitarProximo() {
        btnStep1Next.disabled = !(estado.dataSelecionada && estado.horarioSelecionado);
    }

    function setStepVisual(passo) {
        for (var i = 1; i <= 3; i++) {
            var circle = document.getElementById("circle-" + i);
            circle.classList.remove("active", "done");
            if (i < passo) circle.classList.add("done");
            if (i === passo) circle.classList.add("active");
        }
        document.getElementById("line-1").classList.toggle("done", passo > 1);
        document.getElementById("line-2").classList.toggle("done", passo > 2);
    }

    function irParaPasso(passo) {
        document.getElementById("panel-1").classList.toggle("d-none", passo !== 1);
        document.getElementById("panel-2").classList.toggle("d-none", passo !== 2);
        document.getElementById("panel-3").classList.toggle("d-none", passo !== 3);
        setStepVisual(passo);
    }

    function gerarProtocolo() {
        return Math.floor(100000 + Math.random() * 900000);
    }

    function mostrarRevisao() {
        document.getElementById("resumoData").textContent = dataPorExtenso(estado.dataSelecionada);
        document.getElementById("resumoHorario").textContent = estado.horarioSelecionado;
        document.getElementById("resumoCliente").textContent = usuario.nome;
        irParaPasso(2);
    }

    // Se voltou do login com uma escolha salva, reaplica e pula pro passo 2
    function restaurarPendente() {
        var pendente = lerPendente();
        if (!pendente || !usuario.logado) return;
        limparPendente();

        var card = datesScroll.querySelector('.ag-date-card[data-data="' + pendente.data + '"]');
        var btn = horariosGrid.querySelector('.ag-horario-btn[data-horario="' + pendente.horario + '"]');
        if (!card || !btn) return; // data já passou ou horário não existe mais

        card.click();
        btn.click();
        card.scrollIntoView({ block: "nearest", inline: "center" });
        mostrarRevisao();
    }

    // ---- setas do carrossel de datas ----
    function rolarDatas(direcao) {
        datesScroll.scrollBy({ left: direcao * datesScroll.clientWidth * 0.8, behavior: "smooth" });
    }

    document.getElementById("datesPrev").addEventListener("click", function () { rolarDatas(-1); });
    document.getElementById("datesNext").addEventListener("click", function () { rolarDatas(1); });

    // ---- navegação ----
    btnStep1Next.addEventListener("click", function () {
        if (!usuario.logado) {
            salvarPendente({
                data: formatarData(estado.dataSelecionada),
                horario: estado.horarioSelecionado
            });
            window.location.href = usuario.loginUrl;
            return;
        }
        mostrarRevisao();
    });

    document.getElementById("btnStep2Back").addEventListener("click", function () {
        irParaPasso(1);
    });

    document.getElementById("btnConfirmar").addEventListener("click", function () {
        document.getElementById("confProtocolo").textContent = gerarProtocolo();
        document.getElementById("confData").textContent = dataPorExtenso(estado.dataSelecionada);
        document.getElementById("confHorario").textContent = estado.horarioSelecionado;
        document.getElementById("confCliente").textContent = usuario.nome;
        irParaPasso(3);
    });

    document.getElementById("btnNovoAgendamento").addEventListener("click", function () {
        estado.dataSelecionada = null;
        estado.horarioSelecionado = null;
        gerarDatas();
        gerarHorarios();
        checarHabilitarProximo();
        irParaPasso(1);
    });

    // ---- inicialização ----
    gerarDatas();
    gerarHorarios();
    restaurarPendente();
})();

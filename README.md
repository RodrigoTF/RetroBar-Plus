# RetroBar Plus

Fork modificado do [RetroBar](https://github.com/dremin/RetroBar) (por [dremin](https://github.com/dremin) e contribuidores), mantendo o visual clássico das barras de tarefas do Windows 95, 98, Me, 2000, XP e Vista no Windows 10/11, mas com melhorias de usabilidade voltadas para o uso diário moderno.

> **Aviso de origem:** Este projeto é uma derivação independente baseada no código-fonte aberto do **RetroBar** (licença Apache 2.0). Todo o crédito pela arquitetura base, temas clássicos e integração com o shell do Windows pertence aos autores originais.

---

## O que mudou no RetroBar Plus

* **Agrupamento de botões por aplicativo:** Combina múltiplas janelas do mesmo programa em um único botão na barra de tarefas com nome fixo do aplicativo.
* **Miniaturas DWM em tempo real:** Ao passar o mouse ou clicar em um botão agrupado, um popup exibe miniaturas ao vivo das janelas abertas usando a API nativa do DWM (DwmRegisterThumbnail).
* **Opção nas Propriedades + botão Aplicar:** O agrupamento pode ser ligado ou desligado em tempo real nas Propriedades da barra, agora com um botão **Aplicar** ao lado do **OK** para testar mudanças sem fechar a janela.
* **Alinhamento automático do Menu Iniciar no Windows 11:** Enquanto o RetroBar Plus está em execução, ele define o alinhamento do menu Iniciar do Windows 11 para a **esquerda** (TaskbarAl = 0) com broadcast WM_SETTINGCHANGE, evitando que o menu abra deslocado no centro. Ao encerrar o programa, o alinhamento original é restaurado automaticamente.

---

## Como compilar localmente

Pré-requisito: **.NET SDK** instalado (com suporte ao target `net6.0-windows`).

    git clone https://github.com/RodrigoTF/RetroBar-Plus.git
    cd RetroBar-Plus
    dotnet build RetroBar\RetroBar.csproj -c Release -f net6.0-windows

O executável gerado fica em:
`RetroBar\bin\Release\net6.0-windows\RetroBar.exe`

---

## Créditos e Licença

* **Projeto original:** [RetroBar](https://github.com/dremin/RetroBar) — criado por [dremin](https://github.com/dremin) e comunidade.
* **Integração de Shell:** [ManagedShell](https://github.com/cairoshell/ManagedShell) — por Cairo Desktop Team.
* **Modificações do RetroBar Plus:** [RodrigoTF](https://github.com/RodrigoTF).
* **Licença:** Mantida a licença original **Apache License 2.0** (consulte o arquivo `LICENSE` neste repositório).

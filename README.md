# RetroBar Plus

Fork modificado do [RetroBar](https://github.com/dremin/RetroBar), criado originalmente por [dremin](https://github.com/dremin) e contribuidores.

O objetivo deste fork é manter o visual clássico da barra de tarefas (Windows 95, 98, Me, 2000, XP e Vista) no Windows 10/11, adicionando ajustes práticos para o uso diário moderno.

## O que foi alterado

- **Agrupamento de botões por aplicativo:** Opção para combinar múltiplas janelas do mesmo programa em um único botão com nome fixo.
- **Miniaturas DWM:** Popup com pré-visualização ao vivo das janelas agrupadas ao passar o mouse ou clicar, usando a API nativa do Windows (`DwmRegisterThumbnail`).
- **Controle nas Propriedades e botão Aplicar:** Opção para ativar ou desativar o agrupamento direto na janela de Propriedades, além do botão **Aplicar** ao lado do **OK** para aplicar mudanças sem fechar a janela.
- **Alinhamento automático do Menu Iniciar no Windows 11:** Move o alinhamento do Menu Iniciar do Windows 11 para a esquerda (`TaskbarAl = 0` com `WM_SETTINGCHANGE`) enquanto o RetroBar Plus está aberto, evitando que ele abra no centro. Ao fechar o programa, o alinhamento original do sistema é restaurado.

## Como compilar

Pré-requisito: **.NET SDK** com suporte ao target `net6.0-windows`.

```powershell
git clone [https://github.com/RodrigoTF/RetroBar-Plus.git](https://github.com/RodrigoTF/RetroBar-Plus.git)
cd RetroBar-Plus
dotnet build RetroBar\RetroBar.csproj -c Release -f net6.0-windows

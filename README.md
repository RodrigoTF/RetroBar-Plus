# RetroBar (Fork Personalizado)

Fork do [RetroBar](https://github.com/dremin/RetroBar) com melhorias voltadas ao uso diário no Windows 10/11, mantendo o visual clássico (Windows Vista Aero) sem abrir mão da compatibilidade com aplicativos modernos.

## Principais melhorias neste fork

### 1. Suporte nativo a aplicativos UWP/MSIX no Quick Launch
- Leitura direta dos AUMIDs fixados na barra de tarefas através do registro `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband\Favorites`.
- Extração dos **ícones originais coloridos** via `SHCreateItemFromParsingName` e `IShellItemImageFactory` (`RetroBar/Utilities/PinnedUwpHelper.cs`), sem criar atalhos `.lnk` artificiais na pasta `User Pinned\TaskBar`.
- Execução direta via `shell:AppsFolder\<AUMID>` ao clicar, exibida ao lado dos atalhos Win32 quando a opção **Usar aplicativos fixados na barra de tarefas** está ativa.

### 2. Overflow clássico com chevron (`»`) interativo
- Botão `OverflowButton` (`»`) integrado diretamente ao `DockPanel` de `Toolbar.xaml` com alinhamento do símbolo no topo e área de clique/arraste estendida até a base da barra (comportamento fiel ao Windows Vista).
- **Clique simples:** abre o menu de contexto com os itens excedentes exibindo o **ícone** de cada aplicativo (`ShellFile.SmallIcon`).
- **Arraste horizontal:** ajusta em tempo real a configuração `QuickLaunchMaxIcons` (`Máximo de ícones visíveis`).

### 3. Estabilidade na reordenação e deduplicação
- Filtro de deduplicação (`ApplyPinnedDeduplicationFilter`) reescrito de forma **determinística**, calculando `allowedPaths` antes do `ListCollectionView.Filter` para evitar que ícones desapareçam durante o drag-and-drop ou reavaliações do `ToolbarSorter`.
- Recálculo automático em `Folder.Files.CollectionChanged` via `Dispatcher` ao alternar entre a pasta clássica do Quick Launch e a pasta `User Pinned\TaskBar`.
- `SaveItemOrder()` preserva os itens que estão no menu de overflow para que nenhum atalho seja perdido ao reordenar.

## Compilação e execução

Pré-requisitos: **.NET 6 SDK** (ou superior compatível com `net6.0-windows`).

```powershell
# Compilar em modo Release
dotnet build RetroBar\RetroBar.csproj -c Release -f net6.0-windows

# Executar
Start-Process ".\RetroBar\bin\Release\net6.0-windows\RetroBar.exe"

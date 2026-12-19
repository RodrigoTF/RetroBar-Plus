# RetroBar (Fork Personalizado)

Fork do [RetroBar](https://github.com/dremin/RetroBar) com melhorias voltadas ao uso diario no Windows 10/11, mantendo o visual classico (Windows Vista Aero) sem abrir mao da compatibilidade com aplicativos modernos.

## Principais melhorias neste fork

### 1. Suporte nativo a aplicativos UWP/MSIX no Quick Launch
- Leitura direta dos AUMIDs fixados na barra de tarefas atraves do registro `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband\Favorites`.
- Extracao dos icones originais coloridos via `SHCreateItemFromParsingName` e `IShellItemImageFactory` (`RetroBar/Utilities/PinnedUwpHelper.cs`), sem criar atalhos `.lnk` artificiais na pasta `User Pinned\TaskBar`.
- Execucao direta via `shell:AppsFolder\<AUMID>` ao clicar, exibida ao lado dos atalhos Win32 quando a opcao **Usar aplicativos fixados na barra de tarefas** esta ativa.

### 2. Overflow classico com chevron (») interativo
- Botao `OverflowButton` (») integrado diretamente ao `DockPanel` de `Toolbar.xaml` com alinhamento do simbolo no topo e area de clique/arraste estendida ate a base da barra (comportamento fiel ao Windows Vista).
- **Clique simples:** abre o menu de contexto com os itens excedentes exibindo o icone de cada aplicativo (`ShellFile.SmallIcon`).
- **Arraste horizontal:** ajusta em tempo real a configuracao `QuickLaunchMaxIcons` (`Maximo de icones visiveis`).

### 3. Estabilidade na reordenacao e deduplicacao
- Filtro de deduplicacao (`ApplyPinnedDeduplicationFilter`) reescrito de forma deterministica, calculando `allowedPaths` antes do `ListCollectionView.Filter` para evitar que icones desaparecam durante o drag-and-drop ou reavaliacoes do `ToolbarSorter`.
- Recalculo automatico em `Folder.Files.CollectionChanged` via `Dispatcher` ao alternar entre a pasta classica do Quick Launch e a pasta `User Pinned\TaskBar`.
- `SaveItemOrder()` preserva os itens que estao no menu de overflow para que nenhum atalho seja perdido ao reordenar.

## Compilacao e execucao

Pre-requisitos: **.NET 6 SDK** (ou superior compativel com `net6.0-windows`).

```powershell
# Compilar em modo Release
dotnet build RetroBar\RetroBar.csproj -c Release -f net6.0-windows

# Executar
Start-Process ".\RetroBar\bin\Release\net6.0-windows\RetroBar.exe"
```

## Configuracoes relevantes (`%LOCALAPPDATA%\RetroBar\settings.json`)
- `ShowQuickLaunch`: exibe ou oculta a barra de Inicializacao Rapida.
- `UsePinnedTaskbarItems`: alterna entre a pasta tradicional do Quick Launch e os aplicativos fixados na barra de tarefas (Win32 + UWP/MSIX).
- `QuickLaunchMaxIcons`: define o limite de icones visiveis antes de agrupa-los no chevron (») (`0` = exibir todos).
- `CombineTaskbarButtons`: ativa a deduplicacao de atalhos com o mesmo executavel/argumentos.
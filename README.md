# Git Code Search

A Windows desktop tool for searching many git repositories at once: file contents, commit messages and the history of the code, on the working tree or on any branch.

It is built for people who work with dozens of repositories side by side and want one place to answer questions like *"where is this setting used?"*, *"which commit mentioned this ticket?"* or *"when was this line added?"* without opening each repository in an IDE.

![Search results with the docked preview](docs/screenshots/search-and-preview.png)

## Features

### Three kinds of search

| Search type | What it finds | Powered by |
|---|---|---|
| **Content** | Lines in files that contain the text | `git grep` |
| **Commits** | Commits whose message contains the text, optionally by author | `git log --grep` |
| **History** | Commits that added or removed the text, file by file | `git log -S` / `-G` |

- **Match case**, **whole word** and **regular expression** options next to the search box.
- **File filter** with patterns such as `*.cs;*.csproj`.
- **Branch** selection: the working tree or any local or remote branch; favourite branches come first.
- Searches run in all **active** repositories; inactive ones can still report how many matches they have, and a double click searches them too.

### Results

- Grouped by repository and file, with the match highlighted in every line.
- A summary of results, files, repositories and search time, and a filter that narrows the results without running git again.
- Each search can open in its own tab.
- File names colored by type; the colors are configurable (see [Settings](#settings)).
- Export to a text file, or to Markdown with links to the remote repository.

### Preview

- A docked [Monaco](https://microsoft.github.io/monaco-editor/) editor shows the selected file and follows the selection; **F8** / **Shift+F8** move from hit to hit.
- Above the file, the blame of the hit: who changed the line last, when, and in which commit, with a link to the commit in the remote repository; a line changed in the working tree shows as not committed yet.
- For code history results, a diff editor shows what the commit changed in the file.

![Code history with the change preview, dark theme](docs/screenshots/code-history-dark.png)

### Actions on a result

Open the file, reveal it in Explorer, open the solution that contains it, view the file or commit in the remote repository, copy the path or hash, and open a repository in Cursor or Windows Terminal.

### Command palette

**Ctrl+Shift+P** (or **F1**) lists every command by name: type a few letters, such as `hp` for *Hide the preview*, and press **Enter**. Besides the commands of the toolbar and their shortcuts it offers the search history, the branches, activating or deactivating a repository, a section of the settings and the theme. The commands used most recently come first.

### Global shortcut

**Ctrl+Alt+F** brings up Git Code Search from any application while it runs, also when it is minimized, with the first line of the clipboard in the search box: copy a name in the editor, press the shortcut and press **Enter**. In a regular expression search the copied text is escaped, so it is found as it is. The shortcut, whether the clipboard is used and whether the search starts at once are set in **Settings** > **Search**.

### Running in the background

Closing the window hides Git Code Search in the notification area, where the global shortcut still works; a click on its icon opens the window again, and **Exit** in the menu of the icon ends it. It runs once: starting it again brings up the running one. It can also start with Windows, hidden in the notification area. Both are set in **Settings** > **Search**.

### Repository status

The status bar shows when repositories have commits to pull or push or uncommitted changes, with a summary of all repositories. **Fetch all** updates every repository, and an automatic fetch can run in the background.

## Settings

**Settings** (**Ctrl+,**) has four sections:

- **Repositories**: add all git repositories in a folder, choose the active ones, see their branch, upstream, sync state, local changes and last fetch, and set the automatic fetch interval.
- **Search**: tabs per search, grouping, counting matches in inactive repositories, reporting repositories without the searched branch, the global shortcut and running in the background.
- **Branches**: favourite branches and a regular expression for branches to hide from the branch list.
- **Appearance**: light, dark or system theme, the preview editor theme, and the colors of the file names by extension, with predefined schemes, a palette and the Windows color dialog.

| | |
|---|---|
| ![Repositories settings](docs/screenshots/settings-repositories.png) | ![File colors settings](docs/screenshots/settings-file-colors.png) |

Settings are stored in `%USERPROFILE%\.gitcodesearch`.

## Keyboard shortcuts

| Shortcut | Action |
|---|---|
| **Enter** | Search; on a result, open it (preview, diff or commit) |
| **Ctrl+F** | Go to the search box |
| **Alt+1** / **Alt+2** / **Alt+3** | Search content / commits / history |
| **Alt+C** / **Alt+W** / **Alt+R** | Match case / whole word / regular expression |
| **↑** / **↓**, **F8** / **Shift+F8** | Move through the results, the preview follows |
| **F4** | Show or hide the preview |
| **Esc** | Cancel the search |
| **Ctrl+S** | Save the results |
| **Ctrl+W** | Close the tab |
| **Ctrl+,** | Settings |
| **Ctrl+Shift+P**, **F1** | Command palette |
| **Ctrl+Alt+F** | Bring up the window from any application, with the clipboard in the search box (configurable) |

## Requirements

- Windows 10 or 11
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Git](https://git-scm.com/) 2.44 or newer on the `PATH`; older versions of `git grep` reject `--end-of-options`, and the content search finds nothing
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/), part of current Windows versions, for the preview

## Building

```powershell
dotnet build src/GitCodeSearch.slnx -c Release
```

The application is then in `src/GitCodeSearch/bin/Release/net10.0-windows/GitCodeSearch.exe`. Run the tests with:

```powershell
dotnet test src/GitCodeSearch.slnx
```

## License

MIT, see [LICENSE](LICENSE).

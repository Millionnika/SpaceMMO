## С чего начать
- Сначала прочитай раздел «Сейчас» в [ROADMAP.md](ROADMAP.md). В [README.md](README.md) найди нужную подсистему и открой только относящиеся к задаче файлы.
- При передаче работы обнови в ROADMAP.md результат, фактические проверки, ограничения и ближайший шаг, если они изменились. В README.md обновляй пути и точки входа при их изменении. Не отмечай этап завершённым только по факту компиляции.

- После сетевых и нагрузочных проверок обновляй [LOAD_TESTS.md](LOAD_TESTS.md). Указывай версию протокола и отделяй архивные замеры от новых результатов.

## Unity Editor & CLI Workflow (Token-Saving Rules)
- Editor runs on port 7800 (`SpaceMMO`, Unity `6000.4.3f1`). Always pass `--json --no-banner --quiet` to `unity` commands.
- **Astra (Architect):** Plan architecture, interfaces, and task specs only. Do NOT run Unity CLI builds, recompile loops, or read large generated/meta files.
- **Sol (Programmer):** Implement code changes and verify via `unity recompile --json --no-banner --quiet`. Check live Editor state with `unity status --json --no-banner --quiet` and run scene/editor actions via `unity command ... --json`.
- Never inspect `.meta`, `Library/`, `Temp/`, or `Logs/` unless debugging a specific crash/import error.
- **Read Only What You Touch:** Read only the exact files needed for the current task. Never scan whole folders or re-read files you just wrote unless an error points to them.
- **Skills First:** Use the installed `unity-cli` and `unity-pipeline` skills for Unity Editor actions; never run `unity --help` or guess command flags.

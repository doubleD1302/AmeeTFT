import { esc } from "./core.js";
import { compScore, matchesWords, normalize } from "./search.js";

export function createCommands(actions, entries, shortcuts, searchPage) {
  const dialog = document.querySelector("#command");
  const input = dialog.querySelector("#commandInput");
  const list = dialog.querySelector("#commandResults");
  const empty = dialog.querySelector("#commandEmpty");
  const build = entries => [...actions, ...entries].map(entry => ({
    ...entry,
    title: normalize(entry.label),
    search: normalize([entry.label, entry.type, entry.alias ?? ""].join(" ")),
  }));
  let index = build(entries);
  let results = [];
  let active = 0;

  function select(row, scroll = false) {
    list.children[active]?.setAttribute("aria-selected", "false");
    active = row;
    const option = list.children[active];
    if (!option) {
      input.removeAttribute("aria-activedescendant");
      return;
    }
    option.setAttribute("aria-selected", "true");
    input.setAttribute("aria-activedescendant", option.id);
    if (scroll) option.scrollIntoView({ block: "nearest" });
  }

  function refresh() {
    const query = normalize(input.value);
    results = query ? index
      .map(entry => ({entry, score: weight(entry)})).filter(hit => hit.score)
      .sort((a, b) => b.score - a.score).slice(0, 12).map(hit => hit.entry) : actions;
    function weight({ title, search, comp }) {
      if (title === query) return 110;
      const score = comp ? compScore(comp, query) : 0;
      if (score) return score;
      if (!matchesWords(search, query)) return 0;
      return title.startsWith(query) ? 95 : matchesWords(title, query) ? 75 : 40;
    }
    list.innerHTML = results.map((entry, i) =>
      `<div class="command-option" id="command-option-${i}" data-option="${i}" role="option" aria-selected="false">
        <span class="command-symbol" aria-hidden="true">${entry.image ?? ""}</span>
        <span>${esc(entry.label)}</span>
        <small>${entry.shortcut ? `<kbd>${esc(entry.shortcut)}</kbd>` : esc(entry.type)}</small>
      </div>`).join("");
    empty.hidden = results.length > 0;
    list.scrollTop = 0;
    select(0);
  }

  function open() {
    if (dialog.open) { dialog.close(); return; }
    if (document.querySelector("dialog[open]")) return;
    const variants = document.querySelector(".comp-variants[open]");
    if (variants) variants.open = false;
    input.value = "";
    refresh();
    dialog.showModal();
    input.focus();
  }

  function run(i) {
    const picked = results[i];
    if (!picked) return;
    dialog.close();
    picked.run();
  }

  input.addEventListener("input", refresh);
  dialog.querySelector("#commandClose").addEventListener("click", () => dialog.close());
  dialog.addEventListener("click", e => {
    const option = e.target.closest("[data-option]");
    if (option) run(Number(option.dataset.option));
    if (e.target === dialog) dialog.close();
  });
  dialog.addEventListener("keydown", e => {
    if (e.key === "Escape" && !e.isComposing) {
      e.preventDefault();
      dialog.close();
    }
  });
  input.addEventListener("keydown", e => {
    if (e.isComposing || !results.length) return;
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      select(Math.max(0, Math.min(results.length - 1, active + (e.key === "ArrowDown" ? 1 : -1))), true);
    }
    if (e.key === "Enter") {
      e.preventDefault();
      run(active);
    }
  });
  document.addEventListener("keydown", e => {
    if (!(e.ctrlKey || e.metaKey) || e.altKey || e.shiftKey || e.isComposing) return;
    const key = e.key.toLowerCase();
    if (key === "k") {
      e.preventDefault();
      open();
    } else if (!document.querySelector("dialog[open]") && key === "f") {
      e.preventDefault();
      if (!searchPage()) open();
    } else if (!document.querySelector("dialog[open]") && shortcuts.has(key)) {
      e.preventDefault();
      shortcuts.get(key)();
    }
  });
  return { open, replace(entries) { index = build(entries); } };
}

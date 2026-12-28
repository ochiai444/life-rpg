// 작은 DOM 도우미
export const $ = <T extends HTMLElement = HTMLElement>(sel: string, root: ParentNode = document): T => root.querySelector(sel) as T;

export function esc(text: unknown): string {
  return String(text).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]!);
}

export function html(markup: string): HTMLElement {
  const t = document.createElement("template");
  t.innerHTML = markup.trim();
  return t.content.firstElementChild as HTMLElement;
}

export function toast(icon: string, title: string, message: string, tone: "" | "mint" | "pink" = ""): void {
  const box = document.getElementById("toasts")!;
  const el = html(`<div class="toast panel ${tone}"><div class="ti">${esc(icon)}</div><div><div class="tt">${esc(title)}</div><div class="tm">${esc(message)}</div></div></div>`);
  box.appendChild(el);
  while (box.children.length > 4) box.firstElementChild!.remove();
  setTimeout(() => el.remove(), 3500);
}

export function hearts(n: number, max = 10): string {
  let s = "";
  for (let i = 0; i < max; i++) s += i < n ? "❤" : `<span class="off">❤</span>`;
  return `<div class="hearts">${s}</div>`;
}

export function bar(ratio: number): string {
  return `<div class="bar"><i style="width:${Math.max(0, Math.min(1, ratio)) * 100}%"></i></div>`;
}

export const coinIcon = `<span class="coin-ico">₩</span>`;

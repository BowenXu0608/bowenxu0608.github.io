"use strict";

if (navigator.clipboard && window.isSecureContext) {
  for (const button of document.querySelectorAll("button.copy")) {
    button.hidden = false;
    button.addEventListener("click", async () => {
      const code = button.closest(".code-block").querySelector("pre code");
      try {
        await navigator.clipboard.writeText(code.textContent);
        button.textContent = "已复制";
      } catch {
        button.textContent = "可选中复制";
        code.closest("pre").focus();
      }
      window.setTimeout(() => { button.textContent = "复制"; }, 1800);
    });
  }
}

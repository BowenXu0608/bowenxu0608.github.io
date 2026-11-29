"use strict";

const copyLabels = document.documentElement.lang === "en"
  ? { idle: "Copy", success: "Copied", manual: "Select to copy" }
  : { idle: "复制", success: "已复制", manual: "可选中复制" };

if (navigator.clipboard && window.isSecureContext) {
  for (const button of document.querySelectorAll("button.copy")) {
    button.hidden = false;
    button.addEventListener("click", async () => {
      const code = button.closest(".code-block").querySelector("pre code");
      try {
        await navigator.clipboard.writeText(code.textContent);
        button.textContent = copyLabels.success;
      } catch {
        button.textContent = copyLabels.manual;
        code.closest("pre").focus();
      }
      window.setTimeout(() => { button.textContent = copyLabels.idle; }, 1800);
    });
  }
}

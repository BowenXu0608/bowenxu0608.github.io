const detail = document.getElementById("detail");
const comparison = document.getElementById("comparison");

detail.hidden = false;
detail.addEventListener("click", () => {
  const zoomed = comparison.classList.toggle("is-zoomed");
  detail.setAttribute("aria-pressed", String(zoomed));
});

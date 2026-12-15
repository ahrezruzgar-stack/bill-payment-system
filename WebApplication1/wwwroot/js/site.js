const payoraMenu = document.getElementById("payora-menu");
payoraMenu.addEventListener("keydown", event => {
    if (event.key === "Escape" && payoraMenu.classList.contains("show")) {
        bootstrap.Collapse.getInstance(payoraMenu)?.hide();
        document.querySelector('[aria-controls="payora-menu"]').focus();
    }
});

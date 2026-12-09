import { api } from "/js/api.js?v=4";

const $ = (id) => document.getElementById(id);
const priceFormat = new Intl.NumberFormat("hu-HU", { style: "currency", currency: "HUF", maximumFractionDigits: 2 });
const statusNames = {
  New: "Új",
  Processing: "Feldolgozás alatt",
  Shipped: "Feladva",
  Delivered: "Kézbesítve",
  Cancelled: "Törölve"
};
let editingProduct = null;
let editingCategory = null;
let busy = false;

function showMessage(message, isError = false) {
  $("admin-message").textContent = message;
  $("admin-message").className = `alert ${isError ? "alert-danger" : "alert-success"}`;
}

function handleError(error, prefix = "") {
  if (error.status === 401 || error.status === 403) {
    if (error.status === 401) api.logout();
    $("admin-content").classList.add("d-none");
    $("admin-denied").classList.remove("d-none");
    showMessage(error.status === 401 ? "A bejelentkezés lejárt." : "Nincs adminisztrátori jogosultságod.", true);
    return;
  }
  showMessage(`${prefix}${error.message}`, true);
}

async function runAction(action, successMessage) {
  if (busy) return;
  busy = true;
  $("admin-content").inert = true;
  $("admin-content").setAttribute("aria-busy", "true");
  let saved = false;
  try {
    await action();
    saved = true;
    await loadData();
    showMessage(successMessage);
  } catch (error) {
    handleError(error, saved ? "A művelet sikerült, de az adatok frissítése nem: " : "");
  } finally {
    $("admin-content").inert = false;
    $("admin-content").removeAttribute("aria-busy");
    busy = false;
  }
}

function cell(row, value) {
  const element = document.createElement("td");
  element.textContent = value;
  row.append(element);
}

function button(text, label, style, action) {
  const element = document.createElement("button");
  element.type = "button";
  element.className = `btn btn-sm ${style} me-2 mb-1`;
  element.textContent = text;
  element.setAttribute("aria-label", label);
  element.addEventListener("click", action);
  return element;
}

function resetProduct() {
  editingProduct = null;
  $("product-form").reset();
  $("product-form-heading").textContent = "Új termék";
  $("cancel-product").classList.add("d-none");
}

function editProduct(product) {
  editingProduct = product;
  $("product-form-heading").textContent = `Termék szerkesztése: ${product.name}`;
  $("product-name").value = product.name;
  $("product-category").value = String(product.categoryId);
  $("product-description").value = product.description;
  $("product-price").value = product.price;
  $("product-stock").value = product.stock;
  $("product-image").value = product.imageUrl ?? "";
  $("cancel-product").classList.remove("d-none");
  $("product-name").focus();
}

function renderProducts(products) {
  $("products-empty").classList.toggle("d-none", products.length > 0);
  $("products-list").replaceChildren(...products.map(product => {
    const row = document.createElement("tr");
    cell(row, product.name);
    cell(row, product.categoryName);
    cell(row, priceFormat.format(product.price));
    cell(row, `${product.stock} db`);
    const actions = document.createElement("td");
    actions.append(
      button("Szerkesztés", `${product.name} szerkesztése`, "btn-outline-primary", () => editProduct(product)),
      button("Törlés", `${product.name} törlése`, "btn-outline-danger", () => {
        if (!confirm(`Törlöd a(z) "${product.name}" terméket? A termék a kosarakból is eltűnik.`)) return;
        runAction(async () => {
          await api.deleteProduct(product.id);
          if (editingProduct?.id === product.id) resetProduct();
        }, "A terméket töröltük.");
      })
    );
    row.append(actions);
    return row;
  }));
}

function resetCategory() {
  editingCategory = null;
  $("category-form").reset();
  $("category-form-heading").textContent = "Új kategória";
  $("cancel-category").classList.add("d-none");
}

function editCategory(category) {
  editingCategory = category;
  $("category-form-heading").textContent = `Kategória szerkesztése: ${category.name}`;
  $("category-name").value = category.name;
  $("category-description").value = category.description ?? "";
  $("cancel-category").classList.remove("d-none");
  $("category-name").focus();
}

function renderCategories(categories) {
  const select = $("product-category");
  const selected = select.value;
  select.replaceChildren(new Option("Válassz kategóriát", ""), ...categories.map(c => new Option(c.name, c.id)));
  select.value = categories.some(c => String(c.id) === selected) ? selected : "";
  $("categories-empty").classList.toggle("d-none", categories.length > 0);
  $("categories-list").replaceChildren(...categories.map(category => {
    const row = document.createElement("tr");
    cell(row, category.name);
    cell(row, category.description ?? "");
    cell(row, String(category.productCount));
    const actions = document.createElement("td");
    actions.append(
      button("Szerkesztés", `${category.name} kategória szerkesztése`, "btn-outline-primary", () => editCategory(category)),
      button("Törlés", `${category.name} kategória törlése`, "btn-outline-danger", () => {
        if (!confirm(`Törlöd a(z) "${category.name}" kategóriát?`)) return;
        runAction(async () => {
          await api.deleteCategory(category.id);
          if (editingCategory?.id === category.id) resetCategory();
        }, "A kategóriát töröltük.");
      })
    );
    row.append(actions);
    return row;
  }));
}

function renderOrders(orders) {
  $("orders-empty").classList.toggle("d-none", orders.length > 0);
  $("orders-list").replaceChildren(...orders.map(order => {
    const details = document.createElement("details");
    details.className = "border-bottom py-2";
    const summary = document.createElement("summary");
    summary.textContent = `#${order.id} · ${new Date(order.createdAt).toLocaleString("hu-HU")} · ${statusNames[order.status] ?? order.status} · ${priceFormat.format(order.totalPrice)}`;
    const info = document.createElement("div");
    info.className = "mt-2";
    const shipping = order.shippingMethod === "Pickup" ? "Személyes átvétel"
      : order.shippingMethod === "HomeDelivery" ? "Házhozszállítás" : "Nem rögzített";
    const payment = order.paymentMethod === "Cash" ? "Készpénz"
      : order.paymentMethod === "CashOnDelivery" ? "Utánvét" : "Nem rögzített";
    const lines = [
      `Vásárló: ${order.customerName ?? "Nem rögzített"} · ${order.customerEmail}`,
      `Telefonszám: ${order.phoneNumber ?? "Nem rögzített"}`,
      `Átvétel: ${shipping} · Fizetés: ${payment}`,
      `Átvételi / szállítási cím: ${order.shippingAddress || "Nem rögzített"}`,
      `Számlázási cím: ${order.billingAddress ?? "Nem rögzített"}`,
      `Szállítási díj: ${priceFormat.format(order.shippingFee)}`
    ];
    for (const line of lines) {
      const paragraph = document.createElement("p");
      paragraph.className = "mb-1";
      paragraph.textContent = line;
      info.append(paragraph);
    }
    const items = document.createElement("ul");
    for (const item of order.items) {
      const line = document.createElement("li");
      line.textContent = `${item.productName} · ${item.quantity} db × ${priceFormat.format(item.unitPrice)} = ${priceFormat.format(item.lineTotal)}`;
      items.append(line);
    }
    const form = document.createElement("form");
    form.className = "d-flex flex-wrap gap-2 align-items-center mb-2";
    const label = document.createElement("label");
    label.textContent = "Állapot";
    const select = document.createElement("select");
    select.className = "form-select w-auto";
    select.setAttribute("aria-label", `#${order.id} rendelés állapota`);
    select.append(...Object.entries(statusNames).map(([value, name]) => new Option(name, value)));
    select.value = order.status;
    const submit = document.createElement("button");
    submit.type = "submit";
    submit.className = "btn btn-primary btn-sm";
    submit.textContent = "Állapot mentése";
    select.disabled = order.status === "Cancelled";
    submit.disabled = order.status === "Cancelled";
    form.addEventListener("submit", event => {
      event.preventDefault();
      const status = select.value;
      if (status === "Cancelled" && !confirm(`Törlöd a(z) #${order.id} rendelést? A készlet visszaáll, és az állapot többé nem módosítható.`)) return;
      runAction(() => api.updateOrderStatus(order.id, status), "A rendelés állapotát frissítettük.");
    });
    form.append(label, select, submit);
    details.append(summary, info, items, form);
    return details;
  }));
}

async function loadData() {
  const [products, categories, orders] = await Promise.all([
    api.getProducts(), api.getCategories(), api.getAllOrders()
  ]);
  renderCategories(categories);
  renderProducts(products);
  renderOrders(orders);
}

$("product-form").addEventListener("submit", event => {
  event.preventDefault();
  const product = {
    name: $("product-name").value.trim(),
    description: $("product-description").value.trim(),
    categoryId: Number($("product-category").value),
    price: Number($("product-price").value),
    stock: Number($("product-stock").value),
    imageUrl: $("product-image").value.trim() || null
  };
  if (!product.name) {
    showMessage("Add meg a termék nevét.", true);
    return;
  }
  if (editingProduct) product.expectedStock = editingProduct.stock;
  runAction(async () => {
    if (editingProduct) await api.updateProduct(editingProduct.id, product);
    else await api.createProduct(product);
    resetProduct();
  }, "A terméket mentettük.");
});

$("category-form").addEventListener("submit", event => {
  event.preventDefault();
  const category = {
    name: $("category-name").value.trim(),
    description: $("category-description").value.trim()
  };
  if (!category.name) {
    showMessage("Add meg a kategória nevét.", true);
    return;
  }
  runAction(async () => {
    if (editingCategory) await api.updateCategory(editingCategory.id, category);
    else await api.createCategory(category);
    resetCategory();
  }, "A kategóriát mentettük.");
});

$("cancel-product").addEventListener("click", resetProduct);
$("cancel-category").addEventListener("click", resetCategory);
$("refresh").addEventListener("click", () => runAction(async () => {}, "Az adatokat frissítettük."));

if (api.isAdmin()) {
  $("admin-user").textContent = `Bejelentkezve: ${api.currentUser().fullName}`;
  $("admin-content").classList.remove("d-none");
  await runAction(async () => {}, "Az adatok betöltődtek.");
} else {
  $("admin-denied").classList.remove("d-none");
}

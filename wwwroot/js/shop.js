import { api } from "/js/api.js?v=5";

const $ = (id) => document.getElementById(id);
const priceFormat = new Intl.NumberFormat("hu-HU", { style: "currency", currency: "HUF", maximumFractionDigits: 0 });
let cart = null;
let busy = false;
let checkoutOptions = null;
let reviewedOrder = null;
let productRequestId = 0;
const phonePattern = /^(?:\+36|06)[ -]?(?:[0-9][ -]?){7,8}[0-9]$/;
const addressPattern = /^[1-9][0-9]{3}[ ,]+(?=[^\r\n]*\p{L})[^\r\n]{3,}$/u;
const phoneError = "Adj meg egy magyar telefonszámot +36 vagy 06 előtaggal, például +36 30 123 4567.";
const addressError = (kind) => `A ${kind} cím 4 jegyű irányítószámmal kezdődjön, amelyet további címadatok követnek, például 1111 Budapest, Teszt utca 1.`;

function showMessage(message, isError = false) {
  const element = $("message");
  element.textContent = message;
  element.className = `alert ${isError ? "alert-danger" : "alert-success"}`;
}

function renderSession() {
  const user = api.currentUser();
  $("guest-account").classList.toggle("d-none", !!user);
  $("session").classList.toggle("d-none", !user);
  $("admin-link").classList.toggle("d-none", !user || !api.isAdmin());
  $("cart-login").classList.toggle("d-none", !!user);
  $("cart-content").classList.toggle("d-none", !user);
  $("orders-section").classList.toggle("d-none", !user);
  $("profile-section").classList.toggle("d-none", !user);
  $("user-name").textContent = user ? `Bejelentkezve: ${user.fullName}` : "";
  $("user-email").textContent = user ? `(${user.email})` : "";
  if (!user) {
    $("orders-content").replaceChildren();
    $("load-orders").textContent = "Rendeléseim megjelenítése";
    $("checkout-section").classList.add("d-none");
    $("checkout-form").reset();
    $("checkout-phone").setCustomValidity("");
    $("shipping-address").setCustomValidity("");
    $("billing-address").setCustomValidity("");
    $("profile-details").open = false;
    $("profile-form").reset();
    for (const id of ["profile-name", "profile-phone", "profile-billing", "profile-shipping"])
      $(id).setCustomValidity("");
    invalidateReview();
  }
  renderCart();
}

function renderOrders(orders) {
  const statuses = {
    New: "Új",
    Processing: "Feldolgozás alatt",
    Shipped: "Feladva",
    Delivered: "Kézbesítve",
    Cancelled: "Törölve"
  };
  if (orders.length === 0) {
    const empty = document.createElement("p");
    empty.textContent = "Még nincs rendelésed.";
    $("orders-content").replaceChildren(empty);
    return;
  }
  $("orders-content").replaceChildren(...orders.map((order) => {
    const details = document.createElement("details");
    details.className = "border-bottom py-2";
    const summary = document.createElement("summary");
    const date = new Date(order.createdAt).toLocaleString("hu-HU");
    summary.append(document.createTextNode(`#${order.id} · ${date} · ${priceFormat.format(order.totalPrice)} · `));
    const status = document.createElement("span");
    status.className = `badge ${order.status === "Cancelled" ? "text-bg-danger" : order.status === "Delivered" ? "text-bg-success" : "text-bg-primary"}`;
    status.textContent = `Állapot: ${statuses[order.status] ?? order.status}`;
    summary.append(status);
    const address = document.createElement("p");
    address.className = "mt-2 mb-1";
    address.textContent = order.shippingMethod === "Pickup"
      ? `Személyes átvétel: ${order.shippingAddress} · Készpénz`
      : `Szállítási cím: ${order.shippingAddress}`;
    const items = document.createElement("ul");
    for (const item of order.items) {
      const line = document.createElement("li");
      line.textContent = `${item.productName} · ${item.quantity} db × ${priceFormat.format(item.unitPrice)} = ${priceFormat.format(item.lineTotal)}`;
      items.append(line);
    }
    details.append(summary, address, items);
    if (order.shippingMethod) {
      const info = document.createElement("p");
      info.textContent = `Szállítási díj: ${priceFormat.format(order.shippingFee)} · Számlázási cím: ${order.billingAddress}`;
      details.append(info);
    }
    return details;
  }));
}

function renderCart() {
  invalidateReview();
  if (!cart?.items.length) $("checkout-section").classList.add("d-none");
  $("cart-count").textContent = cart ? `(${cart.itemCount} db)` : "";
  $("cart-empty").classList.toggle("d-none", !cart || cart.items.length > 0);
  $("cart-summary").classList.toggle("d-none", !cart || cart.items.length === 0);
  $("cart-total").textContent = cart ? priceFormat.format(cart.total) : "";
  $("cart-items").replaceChildren(...(cart?.items ?? []).map((item) => {
    const row = document.createElement("div");
    row.className = "d-flex flex-wrap align-items-center gap-2 border-bottom py-2";
    row.innerHTML = `
      <div class="flex-grow-1"><strong></strong><div class="text-muted"></div></div>
      <label>Mennyiség <input class="form-control form-control-sm d-inline-block" style="width: 5rem" type="number" min="1" max="100" step="1" /></label>
      <button type="button" class="btn btn-outline-danger btn-sm">Törlés</button>`;
    row.querySelector("strong").textContent = item.productName;
    row.querySelector(".text-muted").textContent =
      `${priceFormat.format(item.unitPrice)} / db · ${priceFormat.format(item.lineTotal)}`;
    const quantity = row.querySelector("input");
    quantity.value = item.quantity;
    quantity.setAttribute("aria-label", `${item.productName} mennyisége`);
    quantity.addEventListener("change", async () => {
      if (!quantity.validity.valid || !quantity.value) {
        quantity.value = item.quantity;
        showMessage("A mennyiség 1 és 100 közötti egész szám legyen.", true);
        return;
      }
      await cartAction(() => api.updateCartItem(item.productId, Number(quantity.value)), "A kosár frissült.");
    });
    const remove = row.querySelector("button");
    remove.setAttribute("aria-label", `${item.productName} törlése a kosárból`);
    remove.addEventListener("click", () =>
      cartAction(() => api.removeFromCart(item.productId), "A terméket eltávolítottuk a kosárból."));
    return row;
  }));
}

function invalidateReview() {
  reviewedOrder = null;
  $("checkout-review").classList.add("d-none");
}

function validateCheckoutFields() {
  const phone = $("checkout-phone");
  const address = $("shipping-address");
  const billingAddress = $("billing-address");
  const phoneValue = phone.value.trim();
  const addressValue = address.value.trim();
  const billingAddressValue = billingAddress.value.trim();
  const delivery = $("shipping-method").value === "HomeDelivery";
  phone.setCustomValidity(phoneValue && !phonePattern.test(phoneValue) ? phoneError : "");
  address.setCustomValidity(delivery && addressValue && !addressPattern.test(addressValue)
    ? addressError("szállítási") : "");
  billingAddress.setCustomValidity((!delivery || !$("same-billing").checked) &&
    billingAddressValue && !addressPattern.test(billingAddressValue)
    ? addressError("számlázási") : "");
}

function validateProfileFields() {
  const name = $("profile-name");
  name.setCustomValidity(name.value.trim() ? "" : "Add meg a teljes neved.");
  const phone = $("profile-phone");
  const phoneValue = phone.value.trim();
  phone.setCustomValidity(phoneValue && !phonePattern.test(phoneValue) ? phoneError : "");
  for (const [id, kind] of [["profile-billing", "számlázási"], ["profile-shipping", "szállítási"]]) {
    const field = $(id);
    const value = field.value.trim();
    field.setCustomValidity(value && !addressPattern.test(value) ? addressError(kind) : "");
  }
}

function fillProfile(profile) {
  $("profile-name").value = profile.fullName;
  $("profile-phone").value = profile.phoneNumber ?? "";
  $("profile-billing").value = profile.billingAddress ?? "";
  $("profile-shipping").value = profile.shippingAddress ?? "";
  validateProfileFields();
}

function updateCheckoutFields() {
  const delivery = $("shipping-method").value === "HomeDelivery";
  $("shipping-address-group").classList.toggle("d-none", !delivery);
  $("same-billing-group").classList.toggle("d-none", !delivery);
  $("shipping-address").required = delivery;
  validateCheckoutFields();
  const sameBilling = delivery && $("same-billing").checked;
  $("billing-address-group").classList.toggle("d-none", sameBilling);
  $("billing-address").required = !sameBilling;
  $("payment-method").value = delivery ? "CashOnDelivery" : "Cash";
  for (const option of $("payment-method").options) {
    option.disabled = option.value !== $("payment-method").value;
  }
  $("shipping-info").textContent = delivery
    ? `Szállítási díj: ${priceFormat.format(checkoutOptions.homeDeliveryFee)}.`
    : `Átvételi hely: ${checkoutOptions.pickupLocation}. Szállítási díj: 0 Ft.`;
}

function showCheckoutReview(order) {
  const details = $("review-details");
  const lines = [
    `Név: ${order.customerName}`,
    `E-mail: ${order.customerEmail}`,
    `Telefonszám: ${order.phoneNumber}`,
    `Átvétel: ${order.shippingMethod === "Pickup" ? `Személyes átvétel (${checkoutOptions.pickupLocation})` : "Házhozszállítás"}`,
    `Fizetés: ${order.paymentMethod === "Cash" ? "Készpénz személyes átvételkor" : "Utánvét"}`,
    ...(order.shippingAddress ? [`Szállítási cím: ${order.shippingAddress}`] : []),
    `Számlázási cím: ${order.billingAddress}`,
    ...order.expectedItems.map(item => `${item.productName} · ${item.quantity} db × ${priceFormat.format(item.unitPrice)}`),
    `Termékek összesen: ${priceFormat.format(cart.total)}`,
    `Szállítási díj: ${priceFormat.format(order.expectedShippingFee)}`,
    `Fizetendő: ${priceFormat.format(cart.total + order.expectedShippingFee)}`
  ];
  details.replaceChildren(...lines.map(line => {
    const paragraph = document.createElement("p");
    paragraph.className = "mb-1";
    paragraph.textContent = line;
    return paragraph;
  }));
  $("checkout-review").classList.remove("d-none");
  $("confirm-order").focus();
}

function handleError(error) {
  if (error.status === 401 && api.currentUser()) {
    api.logout();
    cart = null;
    renderSession();
    showMessage("A bejelentkezés lejárt. Jelentkezz be újra.", true);
    return;
  }
  showMessage(error.message, true);
}

async function cartAction(action, successMessage) {
  if (busy) return;
  if (!api.currentUser()) {
    showMessage("A kosár használatához előbb jelentkezz be.", true);
    $("email").focus();
    return;
  }
  busy = true;
  try {
    cart = await action();
    renderCart();
    showMessage(successMessage);
  } catch (error) {
    renderCart();
    handleError(error);
  } finally {
    busy = false;
  }
}

function productImage(product) {
  const container = document.createElement("div");
  const placeholder = document.createElement("div");
  placeholder.className = "product-image product-image-placeholder";
  placeholder.textContent = "Nincs termékkép";
  container.append(placeholder);
  if (!product.imageUrl) return container;

  let url;
  try {
    url = new URL(product.imageUrl, location.origin);
  } catch (error) {
    if (!(error instanceof TypeError)) throw error;
    placeholder.textContent = "A termékkép nem jeleníthető meg";
    return container;
  }
  if (url.protocol !== "http:" && url.protocol !== "https:") {
    placeholder.textContent = "A termékkép nem jeleníthető meg";
    return container;
  }
  const image = document.createElement("img");
  image.className = "product-image";
  image.alt = product.name;
  image.loading = "lazy";
  image.addEventListener("error", () => {
    placeholder.textContent = "A termékkép nem jeleníthető meg";
    container.replaceChildren(placeholder);
  });
  image.src = url.href;
  container.replaceChildren(image);
  return container;
}

function renderStockStatus(container, stock) {
  const dot = document.createElement("span");
  dot.className = `stock-dot ${stock <= 0 ? "stock-dot-empty" : stock <= 5 ? "stock-dot-low" : "stock-dot-available"}`;
  dot.setAttribute("aria-hidden", "true");
  const text = stock <= 0 ? "Nincs készleten"
    : stock <= 5 ? `Kevés készleten: ${stock} db` : `Készleten: ${stock} db`;
  container.replaceChildren(dot, document.createTextNode(text));
}

async function showProduct(id) {
  try {
    const product = await api.getProduct(id);
    $("product-dialog-title").textContent = product.name;
    $("product-dialog-image").replaceChildren(productImage(product));
    $("product-dialog-category").textContent = product.categoryName;
    $("product-dialog-description").textContent = product.description;
    renderStockStatus($("product-dialog-stock"), product.stock);
    $("product-dialog-price").textContent = priceFormat.format(product.price);
    $("product-dialog-cart").disabled = product.stock <= 0;
    $("product-dialog-cart").onclick = () => {
      $("product-dialog").close();
      cartAction(() => api.addToCart(product.id), "A termék a kosárba került.");
    };
    if (!$("product-dialog").open) $("product-dialog").showModal();
  } catch (error) {
    handleError(error);
  }
}

function renderProducts(products) {
  $("products-empty").classList.toggle("d-none", products.length > 0);
  $("products").replaceChildren(...products.map((product) => {
    const col = document.createElement("div");
    col.className = "col-12 col-sm-6 col-lg-4";
    col.innerHTML = `
      <div class="card h-100">
        <div class="card-image"></div>
        <div class="card-body d-flex flex-column align-items-start">
          <h3 class="card-title h5"></h3>
          <h4 class="card-subtitle h6 mb-2 text-muted"></h4>
          <p class="card-text"></p>
          <p class="product-stock mb-2"></p>
          <strong class="mb-3"></strong>
          <div class="mt-auto d-flex flex-wrap gap-2">
            <button type="button" class="btn btn-outline-primary product-details">Részletek</button>
            <button type="button" class="btn btn-primary product-cart"></button>
          </div>
        </div>
      </div>`;
    col.querySelector(".card-image").append(productImage(product));
    col.querySelector(".card-title").textContent = product.name;
    col.querySelector(".card-subtitle").textContent = product.categoryName;
    col.querySelector(".card-text").textContent = product.description;
    renderStockStatus(col.querySelector(".product-stock"), product.stock);
    col.querySelector("strong").textContent = priceFormat.format(product.price);
    const details = col.querySelector(".product-details");
    details.setAttribute("aria-label", `${product.name} részletei`);
    details.addEventListener("click", () => showProduct(product.id));
    const button = col.querySelector(".product-cart");
    button.textContent = product.stock > 0 ? "Kosárba" : "Nincs készleten";
    button.disabled = product.stock <= 0;
    button.setAttribute("aria-label", `${product.name} ${product.stock > 0 ? "kosárba helyezése" : "nincs készleten"}`);
    button.addEventListener("click", () =>
      cartAction(() => api.addToCart(product.id), "A termék a kosárba került."));
    return col;
  }));
}

async function loadProducts() {
  const requestId = ++productRequestId;
  const min = $("min-price");
  const max = $("max-price");
  const invalid = !min.validity.valid || !max.validity.valid ||
    (min.value !== "" && max.value !== "" && Number(min.value) > Number(max.value));
  $("filter-message").textContent = invalid ? "Adj meg érvényes árakat; a minimum nem lehet nagyobb a maximumnál." : "";
  if (invalid) return null;
  try {
    const products = await api.getProducts({
      search: $("search").value, categoryId: $("category").value,
      minPrice: min.value, maxPrice: max.value,
      inStock: $("in-stock").checked ? true : undefined, sort: $("sort").value
    });
    if (requestId === productRequestId) renderProducts(products);
  } catch (error) {
    if (requestId === productRequestId) {
      handleError(error);
      return error;
    }
  }
  return null;
}

async function authenticate(action, message) {
  if (busy) return;
  busy = true;
  try {
    await action();
    $("password").value = "";
    $("register-password").value = "";
    $("register-password-confirm").value = "";
    $("register-form").reset();
    $("register-form").classList.add("d-none");
    $("show-register").setAttribute("aria-expanded", "false");
    renderSession();
    showMessage(message);
    cart = await api.getCart();
    renderCart();
  } catch (error) {
    handleError(error);
  } finally {
    busy = false;
  }
}

$("login-form").addEventListener("submit", (event) => {
  event.preventDefault();
  authenticate(() => api.login($("email").value.trim(), $("password").value), "Sikeres bejelentkezés.");
});

$("show-register").addEventListener("click", () => {
  const form = $("register-form");
  const expanded = form.classList.contains("d-none");
  form.classList.toggle("d-none", !expanded);
  $("show-register").setAttribute("aria-expanded", String(expanded));
  if (expanded) $("register-name").focus();
});

$("register-form").addEventListener("submit", (event) => {
  event.preventDefault();
  const name = $("register-name").value.trim();
  if (!name) {
    showMessage("Add meg a teljes neved.", true);
    $("register-name").focus();
    return;
  }
  if ($("register-password").value !== $("register-password-confirm").value) {
    showMessage("A két jelszó nem egyezik.", true);
    $("register-password-confirm").focus();
    return;
  }
  authenticate(
    () => api.register($("register-email").value.trim(), $("register-password").value, name),
    "Sikeres regisztráció, bejelentkeztél."
  );
});

$("logout").addEventListener("click", () => {
  if (busy) return;
  api.logout();
  cart = null;
  renderSession();
  showMessage("Kijelentkeztél.");
});

$("profile-details").addEventListener("toggle", async () => {
  if (!$("profile-details").open) return;
  $("profile-form").inert = true;
  try {
    const profile = await api.getProfile();
    if ($("profile-details").open) fillProfile(profile);
  } catch (error) {
    $("profile-details").open = false;
    handleError(error);
  } finally {
    $("profile-form").inert = false;
  }
});

$("profile-form").addEventListener("input", validateProfileFields);
$("profile-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  if (busy) return;
  validateProfileFields();
  if (!$("profile-form").reportValidity()) return;
  busy = true;
  $("profile-form").inert = true;
  try {
    const profile = await api.updateProfile({
      fullName: $("profile-name").value.trim(),
      phoneNumber: $("profile-phone").value.trim() || null,
      billingAddress: $("profile-billing").value.trim() || null,
      shippingAddress: $("profile-shipping").value.trim() || null
    });
    fillProfile(profile);
    api.setCurrentUserName(profile.fullName);
    $("user-name").textContent = `Bejelentkezve: ${profile.fullName}`;
    showMessage("A profilodat elmentettük. A rendelés indításakor a mentett adatokat töltjük be.");
  } catch (error) {
    handleError(error);
  } finally {
    $("profile-form").inert = false;
    busy = false;
  }
});

$("load-orders").addEventListener("click", async () => {
  if (busy) return;
  busy = true;
  $("load-orders").disabled = true;
  try {
    renderOrders(await api.getMyOrders());
    $("load-orders").textContent = "Rendelések frissítése";
  } catch (error) {
    handleError(error);
  } finally {
    $("load-orders").disabled = false;
    busy = false;
  }
});

$("clear-cart").addEventListener("click", () => cartAction(async () => {
  await api.clearCart();
  return { items: [], total: 0, itemCount: 0 };
}, "A kosarat kiürítettük."));

$("start-checkout").addEventListener("click", async () => {
  if (busy) return;
  busy = true;
  $("start-checkout").disabled = true;
  try {
    const [currentCart, options, profile] = await Promise.all([api.getCart(), api.getCheckoutOptions(), api.getProfile()]);
    cart = currentCart;
    checkoutOptions = options;
    renderCart();
    if (!cart.items.length) {
      showMessage("A kosár üres, nincs mit megrendelni.", true);
      return;
    }
    const user = api.currentUser();
    $("checkout-name").value = profile.fullName;
    $("checkout-email").value = user.email;
    $("checkout-phone").value = profile.phoneNumber ?? "";
    $("shipping-address").value = profile.shippingAddress ?? "";
    $("billing-address").value = profile.billingAddress ?? "";
    $("same-billing").checked = !profile.billingAddress || profile.shippingAddress === profile.billingAddress;
    updateCheckoutFields();
    $("checkout-section").classList.remove("d-none");
    $("checkout-name").focus();
  } catch (error) {
    handleError(error);
  } finally {
    $("start-checkout").disabled = false;
    busy = false;
  }
});

$("shipping-method").addEventListener("change", updateCheckoutFields);
$("same-billing").addEventListener("change", updateCheckoutFields);
$("checkout-form").addEventListener("input", () => {
  invalidateReview();
  validateCheckoutFields();
});
$("checkout-form").addEventListener("change", invalidateReview);
$("checkout-form").addEventListener("submit", (event) => {
  event.preventDefault();
  if (busy || !cart?.items.length || !checkoutOptions) return;
  validateCheckoutFields();
  if (!$("checkout-form").reportValidity()) return;
  const delivery = $("shipping-method").value === "HomeDelivery";
  reviewedOrder = {
    customerName: $("checkout-name").value.trim(),
    customerEmail: $("checkout-email").value.trim(),
    phoneNumber: $("checkout-phone").value.trim(),
    shippingMethod: $("shipping-method").value,
    paymentMethod: $("payment-method").value,
    shippingAddress: delivery ? $("shipping-address").value.trim() : null,
    billingAddress: delivery && $("same-billing").checked
      ? $("shipping-address").value.trim() : $("billing-address").value.trim(),
    expectedShippingFee: delivery ? checkoutOptions.homeDeliveryFee : 0,
    expectedItems: cart.items.map(item => ({
      productId: item.productId,
      productName: item.productName,
      unitPrice: item.unitPrice,
      quantity: item.quantity
    }))
  };
  if (!reviewedOrder.customerName || !reviewedOrder.phoneNumber || !reviewedOrder.billingAddress ||
      (delivery && !reviewedOrder.shippingAddress)) {
    invalidateReview();
    showMessage("Töltsd ki a kötelező rendelési adatokat.", true);
    return;
  }
  showCheckoutReview(reviewedOrder);
});

$("confirm-order").addEventListener("click", async () => {
  if (busy || !reviewedOrder) return;
  busy = true;
  $("confirm-order").disabled = true;
  $("checkout-form").inert = true;
  try {
    const order = await api.placeOrder(reviewedOrder);
    api.setCurrentUserName(order.customerName);
    $("user-name").textContent = `Bejelentkezve: ${order.customerName}`;
    $("profile-details").open = false;
    $("profile-form").reset();
    cart = { items: [], total: 0, itemCount: 0 };
    renderCart();
    $("checkout-form").reset();
    $("orders-content").replaceChildren();
    $("load-orders").textContent = "Rendeléseim megjelenítése";
    const successMessage = `A rendelésedet rögzítettük. Rendelésszám: #${order.id}. Fizetendő: ${priceFormat.format(order.totalPrice)}.`;
    showMessage(successMessage);
    const refreshError = await loadProducts();
    if (refreshError) showMessage(`${successMessage} A terméklista frissítése nem sikerült: ${refreshError.message}`, true);
  } catch (error) {
    invalidateReview();
    if (error.status === 400) {
      try {
        cart = await api.getCart();
        renderCart();
      } catch (refreshError) {
        handleError(refreshError);
        return;
      }
    }
    if (!error.status || error.status >= 500) {
      showMessage("A rendelés eredménye nem ellenőrizhető. Újraküldés előtt nézd meg a saját rendeléseidet.", true);
    } else {
      handleError(error);
    }
  } finally {
    $("confirm-order").disabled = false;
    $("checkout-form").inert = false;
    busy = false;
  }
});

$("search").addEventListener("input", loadProducts);
$("category").addEventListener("change", loadProducts);
for (const id of ["min-price", "max-price", "in-stock", "sort"])
  $(id).addEventListener("change", loadProducts);
$("close-product").addEventListener("click", () => $("product-dialog").close());

renderSession();
if (api.currentUser()) {
  busy = true;
  try {
    cart = await api.getCart();
    renderCart();
  } catch (error) {
    handleError(error);
  } finally {
    busy = false;
  }
}
try {
  for (const category of await api.getCategories()) {
    $("category").add(new Option(category.name, category.id));
  }
} catch (error) {
  handleError(error);
}
await loadProducts();

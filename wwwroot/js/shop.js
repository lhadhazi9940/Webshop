import { api } from "/js/api.js?v=4";

const $ = (id) => document.getElementById(id);
const priceFormat = new Intl.NumberFormat("hu-HU", { style: "currency", currency: "HUF", maximumFractionDigits: 0 });
let cart = null;
let busy = false;
let checkoutOptions = null;
let reviewedOrder = null;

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
    summary.textContent = `#${order.id} · ${date} · ${statuses[order.status] ?? order.status} · ${priceFormat.format(order.totalPrice)}`;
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
  const addressPattern = /^[1-9][0-9]{3}[ ,]+(?=[^\r\n]*\p{L})[^\r\n]{3,}$/u;
  phone.setCustomValidity(phoneValue && !/^(?:\+36|06)[ -]?(?:[0-9][ -]?){7,8}[0-9]$/.test(phoneValue)
    ? "Adj meg egy magyar telefonszámot +36 vagy 06 előtaggal, például +36 30 123 4567." : "");
  address.setCustomValidity(delivery && addressValue && !addressPattern.test(addressValue)
    ? "A szállítási cím 4 jegyű irányítószámmal kezdődjön, amelyet további címadatok követnek, például 1111 Budapest, Teszt utca 1." : "");
  billingAddress.setCustomValidity((!delivery || !$("same-billing").checked) &&
    billingAddressValue && !addressPattern.test(billingAddressValue)
    ? "A számlázási cím 4 jegyű irányítószámmal kezdődjön, amelyet további címadatok követnek, például 1111 Budapest, Teszt utca 1." : "");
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

function renderProducts(products) {
  $("products").replaceChildren(...products.map((product) => {
    const col = document.createElement("div");
    col.className = "col-12 col-sm-6 col-lg-4";
    col.innerHTML = `
      <div class="card h-100">
        <div class="card-body d-flex flex-column align-items-start">
          <h3 class="card-title h5"></h3>
          <h4 class="card-subtitle h6 mb-2 text-muted"></h4>
          <p class="card-text"></p>
          <strong class="mb-3"></strong>
          <button type="button" class="btn btn-primary mt-auto"></button>
        </div>
      </div>`;
    col.querySelector(".card-title").textContent = product.name;
    col.querySelector(".card-subtitle").textContent = product.categoryName;
    col.querySelector(".card-text").textContent = product.description;
    col.querySelector("strong").textContent = priceFormat.format(product.price);
    const button = col.querySelector("button");
    button.textContent = product.stock > 0 ? "Kosárba" : "Nincs készleten";
    button.disabled = product.stock <= 0;
    button.setAttribute("aria-label", `${product.name} ${product.stock > 0 ? "kosárba helyezése" : "nincs készleten"}`);
    button.addEventListener("click", () =>
      cartAction(() => api.addToCart(product.id), "A termék a kosárba került."));
    return col;
  }));
}

async function loadProducts() {
  try {
    renderProducts(await api.getProducts({ search: $("search").value, categoryId: $("category").value }));
  } catch (error) {
    handleError(error);
  }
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
    const [currentCart, options] = await Promise.all([api.getCart(), api.getCheckoutOptions()]);
    cart = currentCart;
    checkoutOptions = options;
    renderCart();
    if (!cart.items.length) {
      showMessage("A kosár üres, nincs mit megrendelni.", true);
      return;
    }
    const user = api.currentUser();
    $("checkout-name").value = user.fullName;
    $("checkout-email").value = user.email;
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
    cart = { items: [], total: 0, itemCount: 0 };
    renderCart();
    $("checkout-form").reset();
    $("orders-content").replaceChildren();
    $("load-orders").textContent = "Rendeléseim megjelenítése";
    showMessage(`A rendelésedet rögzítettük. Rendelésszám: #${order.id}. Fizetendő: ${priceFormat.format(order.totalPrice)}.`);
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

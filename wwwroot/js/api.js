
const API_BASE = "/api";
const TOKEN_KEY = "webshop_token";
const USER_KEY = "webshop_user";

function getToken() {
  return localStorage.getItem(TOKEN_KEY);
}

function saveSession(authResponse) {
  localStorage.setItem(TOKEN_KEY, authResponse.token);
  localStorage.setItem(USER_KEY, JSON.stringify(authResponse.user));
}

async function request(path, { method = "GET", body } = {}) {
  const headers = { "Content-Type": "application/json" };
  const token = getToken();
  if (token) {
    headers["Authorization"] = `Bearer ${token}`;
  }

  const response = await fetch(`${API_BASE}${path}`, {
    method,
    headers,
    body: body ? JSON.stringify(body) : undefined,
  });

  if (response.status === 204) {
    return null;
  }

  const data = await response.json().catch(() => null);
  if (!response.ok) {
    const message = data?.detail ?? data?.title ?? `Hiba történt (${response.status})`;
    throw new Error(message);
  }
  return data;
}

export const api = {
  async register(email, password, fullName) {
    const result = await request("/auth/register", { method: "POST", body: { email, password, fullName } });
    saveSession(result);
    return result.user;
  },
  async login(email, password) {
    const result = await request("/auth/login", { method: "POST", body: { email, password } });
    saveSession(result);
    return result.user;
  },
  logout() {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
  },
  currentUser() {
    const user = localStorage.getItem(USER_KEY);
    return user ? JSON.parse(user) : null;
  },
  isAdmin() {
    return this.currentUser()?.roles?.includes("Admin") ?? false;
  },

  getProducts(filters = {}) {
    const params = new URLSearchParams(
      Object.entries(filters).filter(([, value]) => value !== undefined && value !== null && value !== "")
    );
    const query = params.toString();
    return request(`/products${query ? `?${query}` : ""}`);
  },
  getProduct: (id) => request(`/products/${id}`),
  getCategories: () => request("/categories"),

  getCart: () => request("/cart"),
  addToCart: (productId, quantity = 1) => request("/cart/items", { method: "POST", body: { productId, quantity } }),
  updateCartItem: (productId, quantity) => request(`/cart/items/${productId}`, { method: "PUT", body: { quantity } }),
  removeFromCart: (productId) => request(`/cart/items/${productId}`, { method: "DELETE" }),

  placeOrder: (shippingAddress) => request("/orders", { method: "POST", body: { shippingAddress } }),
  getMyOrders: () => request("/orders"),

  createProduct: (product) => request("/products", { method: "POST", body: product }),
  updateProduct: (id, product) => request(`/products/${id}`, { method: "PUT", body: product }),
  deleteProduct: (id) => request(`/products/${id}`, { method: "DELETE" }),
  createCategory: (category) => request("/categories", { method: "POST", body: category }),
  getAllOrders: () => request("/orders/all"),
  updateOrderStatus: (id, status) => request(`/orders/${id}/status`, { method: "PUT", body: { status } }),
};

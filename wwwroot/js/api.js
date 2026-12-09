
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
    const validationErrors = data?.errors ? Object.values(data.errors).flat().join(" ") : "";
    const message = data?.detail ?? (validationErrors || data?.title || `Hiba történt (${response.status})`);
    const error = new Error(message);
    error.status = response.status;
    throw error;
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
  setCurrentUserName(fullName) {
    const user = this.currentUser();
    if (user) localStorage.setItem(USER_KEY, JSON.stringify({ ...user, fullName }));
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
  getProfile: () => request("/auth/profile"),
  updateProfile: (profile) => request("/auth/profile", { method: "PUT", body: profile }),

  getCart: () => request("/cart"),
  addToCart: (productId, quantity = 1) => request("/cart/items", { method: "POST", body: { productId, quantity } }),
  updateCartItem: (productId, quantity) => request(`/cart/items/${productId}`, { method: "PUT", body: { quantity } }),
  removeFromCart: (productId) => request(`/cart/items/${productId}`, { method: "DELETE" }),
  clearCart: () => request("/cart", { method: "DELETE" }),

  getCheckoutOptions: () => request("/orders/checkout-options"),
  placeOrder: (order) => request("/orders", { method: "POST", body: order }),
  getMyOrders: () => request("/orders"),

  createProduct: (product) => request("/products", { method: "POST", body: product }),
  updateProduct: (id, product) => request(`/products/${id}`, { method: "PUT", body: product }),
  deleteProduct: (id) => request(`/products/${id}`, { method: "DELETE" }),
  createCategory: (category) => request("/categories", { method: "POST", body: category }),
  updateCategory: (id, category) => request(`/categories/${id}`, { method: "PUT", body: category }),
  deleteCategory: (id) => request(`/categories/${id}`, { method: "DELETE" }),
  getAllOrders: () => request("/orders/all"),
  updateOrderStatus: (id, status) => request(`/orders/${id}/status`, { method: "PUT", body: { status } }),
};

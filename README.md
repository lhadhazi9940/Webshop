# Webshop – vizsgaremek

RESTful webshop: **ASP.NET Core Web API (C#, .NET 10)** backend, **SQL Server** adatbázis, webes kliens a `wwwroot` mappában.

## Felépítés

```
Webshop/
├── Controllers/     REST API végpontok (csak a kéréseket fogadják, a logikát a Services végzi)
├── Services/        Üzleti logika (kosár, rendelés, termékek, bejelentkezés, JWT token)
├── Models/          Adatbázis-entitások (Product, Category, Order, ...)
├── Dtos/            Amit az API kiad / fogad (nem az entitásokat adjuk ki közvetlenül)
├── Data/            AppDbContext (EF Core) + DbSeeder (kezdő adatok)
├── Exceptions/      Saját kivételek + egységes hibakezelés (ProblemDetails JSON)
├── wwwroot/         Webes kliens (HTML/CSS/JS) – ide kerül a dizájn; js/api.js hívja az API-t
├── Webshop.Tests/   Automatikus tesztek (xUnit, integrációs tesztek)
├── docs/            Adatbázis leírás, diagram
└── Webshop.http     Kipróbálható API kérések Visual Studióhoz
```

## Használt technológiák

| Technológia | Mire kell |
|---|---|
| ASP.NET Core Web API (.NET 10, C#) | REST szerver |
| Entity Framework Core 10 + SQL Server (LocalDB) | Adatbázis-kezelés kódból (code first, migrációk) |
| ASP.NET Core Identity | Felhasználók, jelszó-hash, szerepkörök (Admin / Customer) |
| JWT (JSON Web Token) | Bejelentkezés REST API-hoz: a kliens tokent küld minden kérésnél |
| Swagger (Swashbuckle) | Interaktív API dokumentáció és tesztelés a böngészőben |
| xUnit + WebApplicationFactory + EF InMemory | Automatikus tesztek |
| Bootstrap | Reszponzív (asztali + mobil) megjelenés a kliensen |

## Indítás (Visual Studio 2026)

1. Nyisd meg a `Webshop.sln` fájlt.
2. **Első alkalommal** hozd létre a migrációt: *Tools → NuGet Package Manager → Package Manager Console*, majd:
   ```
   Add-Migration InitialCreate -Project Webshop
   ```
   (A `Migrations` mappát commitoljátok fel, így a csapat többi tagjának már nem kell ezt futtatnia.)
3. Indítsd el (F5). Induláskor az alkalmazás automatikusan létrehozza a `WebshopDb` adatbázist, és feltölti kezdő adatokkal.
4. Megnyílik a **Swagger** oldal (`/swagger`), ahol minden végpont kipróbálható. A webes kliens a gyökércímen érhető el (`http://localhost:5077/`).

> Parancssorból: `dotnet tool install --global dotnet-ef`, majd `dotnet ef migrations add InitialCreate` és `dotnet run`.

### Kezdő felhasználók

| Szerep | E-mail | Jelszó |
|---|---|---|
| Admin | `admin@webshop.hu` | `Admin123!` |
| Vásárló | `vasarlo@webshop.hu` | `Vasarlo123!` |

**Swaggerben belépés:** `POST /api/auth/login` → a válaszból másold ki a `token` értékét → jobb felül **Authorize** gomb → illeszd be.

## API végpontok

| Metódus | Útvonal | Jogosultság | Leírás |
|---|---|---|---|
| POST | `/api/auth/register` | – | Regisztráció (Customer szerepkör), tokent ad vissza |
| POST | `/api/auth/login` | – | Bejelentkezés, tokent ad vissza |
| GET | `/api/auth/me` | belépve | Saját adatok |
| GET / PUT | `/api/auth/profile` | belépve | Rendeléshez mentett profil megtekintése / módosítása |
| GET | `/api/categories` | – | Kategóriák |
| GET | `/api/categories/{id}` | – | Egy kategória |
| POST / PUT / DELETE | `/api/categories[/{id}]` | Admin | Kategória felvitele / módosítása / törlése |
| GET | `/api/products?search=&categoryId=&minPrice=&maxPrice=&inStock=&sort=` | – | Terméklista szűréssel és rendezéssel |
| GET | `/api/products/{id}` | – | Termék adatlap |
| POST / PUT / DELETE | `/api/products[/{id}]` | Admin | Termék felvitele / módosítása / törlése (soft delete) |
| GET | `/api/cart` | belépve | Saját kosár (tételek, végösszeg) |
| POST | `/api/cart/items` | belépve | Kosárba tétel `{ productId, quantity }` |
| PUT | `/api/cart/items/{productId}` | belépve | Darabszám módosítása `{ quantity }` |
| DELETE | `/api/cart/items/{productId}` | belépve | Tétel törlése a kosárból |
| DELETE | `/api/cart` | belépve | Kosár ürítése |
| GET | `/api/orders/checkout-options` | belépve | Aktuális szállítási díj és átvételi hely |
| POST | `/api/orders` | belépve | Rendelés leadása ügyfél-, számlázási és átvételi adatokkal, valamint az ellenőrzött kosárral |
| GET | `/api/orders` | belépve | Saját rendelések |
| GET | `/api/orders/{id}` | belépve | Egy rendelés (vásárló csak a sajátját látja) |
| GET | `/api/orders/all` | Admin | Összes rendelés |
| PUT | `/api/orders/{id}/status` | Admin | Állapot módosítása `{ status: "Shipped" }`; `Cancelled` esetén a készlet visszaáll |

**Válaszkódok:** `200` OK, `201` létrehozva, `204` törölve, `400` hibás adat / üzleti szabály, `401` nincs bejelentkezve, `403` nincs jogosultság, `404` nem található. Hiba esetén a válasz egységes JSON (`title`, `detail`).

## Frontend bekötése

A `wwwroot/js/api.js` minden API hívást egy függvénybe csomagol (`api.login`, `api.getProducts`, `api.addToCart`, `api.placeOrder`, …), és kezeli a tokent is. A dizájn oldalain így elég:

```html
<script type="module">
  import { api } from "/js/api.js";
  const products = await api.getProducts({ search: "póló" });
</script>
```

A `wwwroot/index.html` terméklistát, regisztrációt és bejelentkezést tartalmaz. Bejelentkezés után a felhasználó kezelheti a kosarát, rendelést adhat le, és megtekintheti a saját rendeléseit. Az összesítő elfogadása után a rendszer a rendelés számát az oldalon mutatja; e-mailt nem küld.

A terméklistában a képek az admin által megadott URL-ről jelennek meg; hiányzó vagy hibás kép esetén helyettesítő szöveg látható. A készletjelző 0 darabnál piros, 1–5 darabnál sárga, 6 darabtól zöld; az állapotot szöveg is jelzi. A részletek gomb az aktuális termékadatokat és készletet mutatja, és innen is kosárba lehet tenni a terméket. Név, kategória, ár és készlet szerint lehet szűrni, név vagy ár szerint rendezni. Az API `sort` értékei: `NameAscending` (alapértelmezett), `NameDescending`, `PriceAscending`, `PriceDescending`; `inStock=true` esetén csak a készleten lévő termékek szerepelnek.

A bejelentkezett felhasználó profiljában szerkesztheti a nevét, telefonszámát és számlázási/szállítási címét; a néven kívüli adatok opcionálisak. Rendelés indításakor a rendszer a mentett adatokat tölti be. Sikeres rendelés a nevét, telefonszámát és számlázási címét frissíti, házhozszállításnál a szállítási címét is; személyes átvételkor a korábban mentett szállítási cím megmarad. A rendeléskor megadott e-mail-cím nem módosítja a bejelentkezési e-mail-címet. A rendelés és a profil frissítése ugyanabban a tranzakcióban történik. A profilmezőket a `CustomerProfile` migráció adja az adatbázishoz.

Az adminisztrátor bejelentkezés után az **Adminfelület** gombbal éri el a termékek, készlet, kategóriák és rendelések kezelését. Terméktörléskor a termék inaktívvá válik, és kikerül a kosarakból; a felületen nem állítható vissza. Kategória csak akkor törölhető, ha sem aktív, sem inaktív termék nem tartozik hozzá. Az adminfelület termékmódosításkor elküldi a betöltött `expectedStock` értéket: ha a készlet megváltozott, a mentés elutasítva, így az admin frissítés és ismételt kiválasztás után dönthet a módosításról. Az érték opcionális a régebbi API-kliensek számára.

Átvétel: személyesen, készpénzzel (helye egyeztetés alapján), vagy házhozszállítással és utánvéttel (1 000 Ft). A szállítási díjat a szerver számítja és a rendeléshez menti. Rendelés előtt az API ellenőrzi a jóváhagyott kosarat és árat, a szállítási díjat, valamint a készletet. Korábbi rendelésekben az új adatok nem feltétlenül állnak rendelkezésre. A kibővített rendelési adatokhoz az alkalmazás induláskor futtatja a migrációt.

A telefonszám magyar `+36` vagy `06` előtaggal, az előtag után 8–9 számjeggyel adható meg; a számjegyek között szóköz vagy kötőjel használható (például `+36 30 123 4567`). A számlázási cím és házhozszállításnál a szállítási cím négyjegyű, nem nullával kezdődő irányítószámmal kezdődjön, amelyet szóközzel vagy vesszővel elválasztott, legalább három karakteres, betűt tartalmazó címadat követ (például `1111 Budapest, Teszt utca 1.`). Ez formátumellenőrzés, nem igazolja az adatok valódiságát. Személyes átvételnél nincs szükség szállítási címre.

## Tesztek

Visual Studio: *Test → Run All Tests* (vagy `dotnet test`). A tesztek a teljes API-t elindítják memóriában futó adatbázissal, és valódi HTTP kérésekkel ellenőrzik:

- regisztráció, bejelentkezés, hibás jelszó, token nélküli hozzáférés;
- termékek listázása, szűrése, jogosultságok (vendég 401, vásárló 403, admin 201), validáció;
- kosár: darabszám összeadása, készletkorlát, törlés;
- rendelés: üres kosár, készletcsökkenés, kosár ürülése, ár rögzítése, más rendelésének elrejtése, törléskor készlet-visszaállítás.

A tesztek eredményéről (Test Explorer képernyőkép) készült kép a tesztelési dokumentációba kerül.

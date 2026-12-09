# Adatbázis

Az adatbázis **Microsoft SQL Server** (fejlesztéskor LocalDB), neve `WebshopDb`.
A táblákat az **Entity Framework Core** hozza létre a C# modellosztályokból (*code first* + migrációk).

## Adatbázismodell-diagram

```mermaid
erDiagram
    AspNetUsers ||--o{ CartItems : "kosara"
    AspNetUsers ||--o{ Orders : "rendelései"
    AspNetUsers ||--o{ AspNetUserRoles : ""
    AspNetRoles ||--o{ AspNetUserRoles : ""
    Categories ||--o{ Products : "tartalmaz"
    Products ||--o{ CartItems : ""
    Products ||--o{ OrderItems : ""
    Orders ||--|{ OrderItems : "tételei"

    AspNetUsers {
        nvarchar Id PK
        nvarchar Email
        nvarchar UserName
        nvarchar PasswordHash
        nvarchar FullName
    }
    AspNetRoles {
        nvarchar Id PK
        nvarchar Name "Admin / Customer"
    }
    AspNetUserRoles {
        nvarchar UserId PK, FK
        nvarchar RoleId PK, FK
    }
    Categories {
        int Id PK
        nvarchar Name "egyedi"
        nvarchar Description
    }
    Products {
        int Id PK
        nvarchar Name
        nvarchar Description
        decimal Price
        int Stock
        nvarchar ImageUrl
        bit IsActive
        datetime2 CreatedAt
        int CategoryId FK
    }
    CartItems {
        int Id PK
        nvarchar UserId FK
        int ProductId FK
        int Quantity
    }
    Orders {
        int Id PK
        nvarchar UserId FK
        datetime2 CreatedAt
        nvarchar Status
        decimal TotalPrice
        nvarchar ShippingAddress
        nvarchar CustomerName
        nvarchar ContactEmail
        nvarchar PhoneNumber
        nvarchar BillingAddress
        nvarchar ShippingMethod
        nvarchar PaymentMethod
        decimal ShippingFee
    }
    OrderItems {
        int Id PK
        int OrderId FK
        int ProductId FK
        nvarchar ProductName
        decimal UnitPrice
        int Quantity
    }
```

> Az Identity további belső táblái (AspNetUserClaims, AspNetUserLogins, AspNetUserTokens, AspNetRoleClaims) a diagramon nem szerepelnek, a webshop nem használja őket.

## Táblák és kapcsolatok

| Tábla | Tartalom | Kapcsolatok |
|---|---|---|
| `AspNetUsers` | Felhasználók (az Identity kezeli, a jelszó csak hash-elve van tárolva) | 1 felhasználó → sok kosártétel, sok rendelés |
| `AspNetRoles`, `AspNetUserRoles` | Szerepkörök: `Admin`, `Customer` | felhasználó ↔ szerepkör (N:M) |
| `Categories` | Termékkategóriák | 1 kategória → sok termék. Nem törölhető, amíg van terméke. |
| `Products` | Termékek, ár, készlet | Törléskor csak `IsActive = 0` lesz (soft delete), mert régi rendelések hivatkozhatnak rá. |
| `CartItems` | Kosár tételei | (UserId, ProductId) páros egyedi: egy termék egyszer van a kosárban, a darabszám nő. |
| `Orders` | Rendelés fejléce: vevő- és címadatok, átvételi és fizetési mód, szállítási díj, végösszeg | Állapot: `New`, `Processing`, `Shipped`, `Delivered`, `Cancelled`. A migráció előtti rendelések új mezői üresek lehetnek. |
| `OrderItems` | Rendelés tételei | A termék **neve és ára a rendelés pillanatában** mentődik, így későbbi árváltozás nem módosítja a régi rendeléseket. |

## Diagram és export (dump) elkészítése a vizsgaanyaghoz

**Diagram:** SQL Server Management Studio (SSMS) → `WebshopDb` → *Database Diagrams* → *New Database Diagram* → összes tábla kijelölése. Vagy a fenti Mermaid diagram (a GitHub automatikusan kirajzolja).

**Export (dump):** SSMS → jobb klikk a `WebshopDb`-n → *Tasks* → *Generate Scripts…* → *Advanced* → *Types of data to script* = **Schema and data** → mentés `docs/webshop_dump.sql` néven.

# Проверка сайта и что за что отвечает

Запуск: `dotnet run` → http://localhost:5080 (Swagger: /swagger).
Аккаунты: `seeker@portal.local` / `landlord@portal.local` (Demo123!), `admin@portal.local` (Admin123!).
Сброс данных: остановить сайт и удалить папку `App_Data/`.

## Список проверки

### Гость (без входа)
- [ ] Главная `/`: «горячие предложения», поиск, карточки со скидкой к среднему €/м² района
- [ ] `/Listings`: фильтры (цена, комнаты, район, площадь, текст), сортировка, страницы
- [ ] Карточка `/Listings/Details/{id}`: фото, цена, карта, кнопки арендатора не видны
- [ ] `/Map`: объявления на карте
- [ ] `/Stats`: средняя цена €/м² по районам
- [ ] Язык ET / RU / EN и тёмная/светлая тема (кнопка «Hele» / «Tume»)
- [ ] `/Listings/Create` и `/Payments` без входа отправляют на страницу входа
- [ ] Регистрация `/Account/Register` (роль Seeker или Landlord), вход, выход (без пустой страницы)

### Seeker (арендатор)
- [ ] Избранное: сердечко на объявлении, список в «Lemmikud»
- [ ] «Saada päring»: сообщение + телефон отправляется
- [ ] Сохранённый поиск: кнопка «Salvesta see otsing» на `/Listings`, список в «Salvestatud otsingud»
- [ ] «Rendi korter»: выбор даты и срока, итог пересчитывается
- [ ] Оплата картой `4242 4242 4242 4242` проходит, `4000 0000 0000 0002` отклоняется
- [ ] Первая аренда со скидкой 10 %, вторая без скидки
- [ ] Чек открывается, кнопка «Prindi / salvesta PDF» работает
- [ ] Снятая квартира пропала из поиска, в карточке «Üüritud»
- [ ] «Minu üürid»: список своих платежей
- [ ] Свою квартиру снять нельзя (у арендодателя нет кнопки)

### Landlord (арендодатель)
- [ ] «+ Lisa kuulutus»: все поля, несколько фото, карта
- [ ] Адрес → кнопка «Leia aadressi järgi» ставит маркер (нужен интернет), маркер можно перетащить
- [ ] После сохранения всплывающее окно со ссылкой на объявление
- [ ] «Minu kuulutused»: свои объявления, «Muuda», «Kustuta»
- [ ] Редактирование: добавить и удалить фото
- [ ] «Saabunud päringud»: запрос арендатора виден; при открытой странице приходит сразу (WebSocket, плашка «ühendatud»)
- [ ] «Laekumised»: платежи за свои квартиры, чеки; уведомление 🔔 об аренде
- [ ] Чужое объявление изменить нельзя

### Admin
- [ ] `/Admin`: список пользователей, блокировка/разблокировка (себя нельзя)
- [ ] Удаление любого объявления
- [ ] «Maksed»: все платежи и сводка (число аренд, сумма, скидки)

### Фоновая служба и API
- [ ] В консоли: «Worker started, interval 01:00:00»
- [ ] Просроченное объявление пропадает из поиска после часового запуска
- [ ] Сохранённый поиск: новое подходящее объявление создаёт уведомление
- [ ] `/swagger`: «Authorize» с токеном из `POST /api/auth/login`, вызовы по ролям
- [ ] WebSocket `/ws/inquiries?access_token=…` принимает только Landlord

## Что за что отвечает

| Что | Где в проекте |
|---|---|
| Запуск, подключение всех частей, Swagger, JWT, WebSocket, язык | `Program.cs` |
| Настройки: БД, JWT, демо-аккаунты, Worker, скидка | `appsettings.json` |
| Таблицы БД (объявления, фото, избранное, запросы, поиски, уведомления, платежи) | `Domain/Entities.cs`, `Data/AppDbContext.cs`, `Migrations/` |
| Демо-данные (46 квартир, аккаунты, фото) | `Data/DbSeeder.cs`, `SeedData/` |
| Формы запросов/ответов API и проверка полей | `Dtos/Dtos.cs` |
| Вся бизнес-логика | `Services/` (`ListingService`, `ImageService`, `FavoriteService`, `InquiryService`, `SavedSearchService`, `PaymentService`, `AuthService`, статистика и уведомления) |
| REST API | `Controllers/` |
| Страницы сайта | `Pages/` (главная, `Listings/`, `Payments/`, `Account/`, `Admin/`, карта, статистика, избранное, уведомления) |
| Шапка, подвал, всплывающие окна, тема | `Pages/Shared/_Layout.cshtml` |
| Карточка объявления, выбор файлов | `Pages/Shared/_ListingCard.cshtml`, `_FilePicker.cshtml` |
| Форма объявления и карта с поиском адреса | `Pages/Listings/_Form.cshtml` |
| Оплата и чеки | `Pages/Payments/`, `Services/PaymentService.cs` |
| WebSocket для запросов | `Infrastructure/InquiryWebSocketHub.cs` |
| Ошибки в виде JSON | `Infrastructure/Errors.cs` |
| Перевод ET → RU/EN | `Infrastructure/Translations.cs`, `Localizer.cs` |
| Ежечасная фоновая служба | `Services/Background/` |
| Оформление | `wwwroot/css/comic.css` |
| Загруженные фото | `wwwroot/uploads/` |
| Кто что может | `ROLES.md` |

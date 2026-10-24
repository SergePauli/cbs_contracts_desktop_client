# Изменения модели оплаты

## Contract

- `stage_payment` (`boolean`, `null: false`, по умолчанию `false`) — определяет
  уровень хранения оплаты:
  - `false` — оплата относится ко всему контракту;
  - `true` — оплата ведётся отдельно для этапов.
- `has_one :payment, as: :payable` — оплата контракта. Связь используется
  только при `stage_payment = false`.
- Поддерживается вложенное сохранение через `payment_attributes`.
- Контракт нельзя сохранить с собственной оплатой при включённой поэтапной
  оплате. При выключенной поэтапной оплате платежи у этапов запрещены.

## Stage

- `has_one :payment, as: :payable` — оплата отдельного этапа. Связь используется
  только когда у контракта `stage_payment = true`.
- Поддерживается вложенное сохранение через `payment_attributes`.
- Оплату этапа нельзя сохранить, если у его контракта выключена поэтапная
  оплата.

## Payment

`Payment` содержит финансовые данные контракта или этапа и связан с владельцем
полиморфной связью `belongs_to :payable, polymorphic: true`.

Связь является отношением 1:1. Уникальный индекс по `payable_type` и
`payable_id` запрещает создание нескольких оплат для одного владельца.

### Поля

| Поле | Тип | Назначение |
| --- | --- | --- |
| `id` | `bigint` | Идентификатор записи |
| `payable_type` | `string` | Тип владельца: `Contract` или `Stage` |
| `payable_id` | `bigint` | Идентификатор контракта или этапа |
| `payment_at` | `date` | Дата оплаты |
| `prepayment_at` | `date` | Дата предоплаты |
| `invoice_at` | `date` | Дата выставления счёта на оплату |
| `payment_deadline_kind` | `integer` | Режим срока оплаты: `c_plan`, `c_days` или `w_days` |
| `payment_duration` | `integer` | Количество дней на оплату |
| `payment_deadline_at` | `date` | Крайний срок оплаты |
| `is_funded` | `boolean` | Признак бухгалтерского закрытия |
| `funded_at` | `date` | Дата бухгалтерского закрытия |
| `description` | `string` | Примечание к оплате |
| `list_key` | `uuid` | Служебный ключ списка и логирования |
| `created_at` | `datetime` | Дата создания записи |
| `updated_at` | `datetime` | Дата последнего изменения записи |

`payment_at` не является обязательным: запись может содержать сведения о
счёте, сроке оплаты или бухгалтерском закрытии до фактической оплаты.


## Изменения пресетов YrestAPI для клиентов

Этот раздел описывает пресеты чтения из `YrestAPI/db/Contract.yml`,
`Stage.yml` и `Payment.yml`. Имена пресетов и состав ответов относятся к
YrestAPI; вложенная запись через первичный API использует `payment_attributes`.

### Contract

| Пресет | Изменение ответа |
| --- | --- |
| `stage` | Добавлены `stage_payment` (boolean) и `payment` в составе `Payment.edit` |
| `list` | Наследует новые поля из `stage`; обновлён расчёт `is_funded` и `funded_at` |
| `edit` | Наследует новые поля из `list`; в `stages` используется обновлённый `Stage.card` с вложенной оплатой |

В `Stage.list` вложенный `contract` использует `Contract.stage`, поэтому
клиент получает `contract.stage_payment` и `contract.payment`.

Поля `Contract.list.is_funded` и `Contract.list.funded_at` (также доступные
в `Contract.edit`) остаются на верхнем уровне, но теперь берутся из `payments`:

- При `stage_payment = false` возвращаются значения собственной оплаты
  контракта. При отсутствии записи оба значения — `null`.
- При `stage_payment = true` значение `is_funded` равно `true`, если сумма
  признаков закрытия оплат равна количеству этапов; `false`, если эта сумма
  равна нулю; в остальных случаях — `null`. Отсутствующая оплата или
  `is_funded = null` не считается закрытием. Если нет этапов или все признаки
  отсутствуют, результат — `null`.
- При `stage_payment = true` значение `funded_at` — максимальная дата
  бухгалтерского закрытия среди оплат этапов; при отсутствии дат — `null`.

### Stage

В пресетах `list` и `card` добавлен объект `payment` в составе `Payment.edit`.
Следующие поля удалены с верхнего уровня этапа:

| Старый путь в ответе | Новый путь |
| --- | --- |
| `payment_at` | `payment.payment_at` |
| `prepayment_at` | `payment.prepayment_at` |
| `invoice_at` | `payment.invoice_at` |
| `payment_deadline_at` | `payment.payment_deadline_at` |
| `is_funded` | `payment.is_funded` |
| `funded_at` | `payment.funded_at` |
| `payment_deadline_kind` (ранее в `card`) | `payment.payment_deadline_kind` (в `list` и `card`) |
| `payment_duration` (ранее в `card`) | `payment.payment_duration` (в `list` и `card`) |

Даты оплаты во вложенном объекте имеют тип `date`; ранее поля дат этапа
были описаны как `datetime`. Поля `deadline_kind`, `duration`, `start_at`
и `deadline_at` по-прежнему относятся к выполнению этапа.

### Payment

| Пресет | Состав |
| --- | --- |
| `item` | Только `id` |
| `edit` | `id`, `payment_at`, `prepayment_at`, `invoice_at`, `payment_deadline_kind`, `payment_duration`, `payment_deadline_at`, `is_funded`, `funded_at`, `description`, `list_key` |
| `card` | Все поля `edit`, а также `payable_type`, `payable_id`, `created_at`, `updated_at` |
| `list` | Совпадает с `card` |

`payment_deadline_kind` описан как `int` с `localize: true`: представление
в ответе зависит от настроек локализации YrestAPI. `payment_duration` — `int`,
`is_funded` — `bool`, `description` — `string`, `list_key` — `UUID`.
Поля дат оплаты и закрытия имеют тип `date`, служебные даты создания и
изменения — `datetime`.

Во вложенном `payment` контракта или этапа используется `edit`, поэтому
поля владельца и служебные даты туда не включаются. В `card` и `list`
владелец представлен парой `payable_type` / `payable_id`; вложенный объект
`payable` в эти пресеты не включён.

### Переход клиентов на новую структуру

1. Определяйте уровень оплаты по `contract.stage_payment`: при `false`
   используйте `contract.payment`, при `true` — `stage.payment`.
2. Замените обращения к прежним полям оплаты этапа на пути через `payment`
   из таблицы выше, включая этапы внутри `Contract.edit.stages`.
3. Обрабатывайте отсутствие записи оплаты и пустую `payment_at` отдельно:
   запись может содержать счёт, срок оплаты или сведения о закрытии до оплаты.
4. Для записи через первичный API передавайте поля в `payment_attributes`
   соответствующего контракта или этапа. Название `payment` описывает объект
   чтения и не заменяет имя параметра вложенного сохранения.

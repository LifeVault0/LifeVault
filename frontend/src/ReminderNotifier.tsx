import { useEffect, useRef, useState } from 'react'

const API_URL = 'http://localhost:5127/api/reminders'

// Listeyi backend'den yenileme ve saati kontrol etme aralıkları
const FETCH_INTERVAL = 60_000
const CHECK_INTERVAL = 5_000

// Tarayıcıda saklanan kayıtlar (sayfa yenilenince kaybolmasın diye)
const DISMISSED_KEY = 'lifevault.reminders.dismissed'
const NOTIFIED_KEY = 'lifevault.reminders.notified'
const MAX_STORED_KEYS = 500

interface Reminder {
  id: number
  title: string
  dateTime: string
  completed: boolean
}

interface ReminderNotifierProps {
  accessToken: string
  // Hatırlatıcılar değiştikçe artar, liste yeniden yüklenir
  version: number
  onChanged: () => void
  onOpenReminders: () => void
  onUnauthorized: () => void
}

// Tarih de anahtara dahil: tarihi değişen hatırlatıcı yeniden bildirilir
function getKey(reminder: Reminder): string {
  return `${reminder.id}|${new Date(reminder.dateTime).getTime()}`
}

function readKeys(storageKey: string): string[] {
  try {
    const value: unknown = JSON.parse(
      localStorage.getItem(storageKey) ?? '[]'
    )
    return Array.isArray(value) ? value : []
  } catch {
    return []
  }
}

function addKeys(storageKey: string, keys: string[]): string[] {
  const updated = [
    ...new Set([...readKeys(storageKey), ...keys])
  ].slice(-MAX_STORED_KEYS)

  try {
    localStorage.setItem(storageKey, JSON.stringify(updated))
  } catch {
    // Depolama kapalıysa kayıt yalnızca bu sayfa için geçerli olur
  }

  return updated
}

function showBrowserNotification(
  title: string,
  body: string,
  tag: string,
  onClick: () => void
) {
  if (
    !('Notification' in window) ||
    Notification.permission !== 'granted'
  ) {
    return
  }

  try {
    // Aynı tag, birden fazla sekmede çift bildirimi önler
    const notification = new Notification(title, { body, tag })

    notification.onclick = () => {
      window.focus()
      onClick()
      notification.close()
    }
  } catch {
    // Bazı mobil tarayıcılar desteklemez, uygulama içi uyarı yeterli
  }
}

function ReminderNotifier({
  accessToken,
  version,
  onChanged,
  onOpenReminders,
  onUnauthorized
}: ReminderNotifierProps) {

  const [reminders, setReminders] = useState<Reminder[]>([])
  const [now, setNow] = useState(() => Date.now())

  const [dismissed, setDismissed] = useState(
    () => readKeys(DISMISSED_KEY)
  )
  // Bu sayfada bildirilenler (tarayıcı depolaması kapalıysa da çalışsın)
  const notifiedRef = useRef(new Set<string>())

  const [completingId, setCompletingId] =
    useState<number | null>(null)
  const [error, setError] = useState('')

  // Hatırlatıcıları yükle ve düzenli olarak yenile
  useEffect(() => {
    const controller = new AbortController()

    async function loadReminders() {
      try {
        const response = await fetch(API_URL, {
          headers: { Authorization: `Bearer ${accessToken}` },
          signal: controller.signal
        })

        // Oturum süresi dolduysa kullanıcıyı arka planda dışarı atma
        // (yazdığı not kaybolabilir), eldeki listeyle devam et.
        if (!response.ok) return

        const data: Reminder[] = await response.json()

        if (!controller.signal.aborted) {
          setReminders(data)
        }
      } catch {
        // Bağlantı yoksa eldeki listeyle devam et, sonra tekrar dene
      }
    }

    void loadReminders()
    const interval = window.setInterval(
      loadReminders, FETCH_INTERVAL
    )

    return () => {
      controller.abort()
      window.clearInterval(interval)
    }
  }, [accessToken, version])

  // Saati takip et
  useEffect(() => {
    const interval = window.setInterval(
      () => setNow(Date.now()), CHECK_INTERVAL
    )

    return () => window.clearInterval(interval)
  }, [])

  const dueReminders = reminders.filter(reminder =>
    !reminder.completed &&
    new Date(reminder.dateTime).getTime() <= now &&
    !dismissed.includes(getKey(reminder))
  )

  // Zamanı yeni gelenler için bir kez tarayıcı bildirimi göster
  useEffect(() => {
    const fresh = dueReminders.filter(
      reminder => !notifiedRef.current.has(getKey(reminder))
    )

    if (fresh.length === 0) return

    const keys = fresh.map(getKey)

    // Başka bir sekme bildirdiyse tekrar bildirme
    const stored = readKeys(NOTIFIED_KEY)
    const unannounced = fresh.filter(
      reminder => !stored.includes(getKey(reminder))
    )

    if (unannounced.length > 3) {
      showBrowserNotification(
        '🔔 LifeVault',
        `Zamanı gelen ${unannounced.length} hatırlatıcın var.`,
        'lifevault-summary',
        onOpenReminders
      )
    } else {
      unannounced.forEach(reminder =>
        showBrowserNotification(
          `🔔 ${reminder.title}`,
          `Zamanı geldi: ${new Date(reminder.dateTime)
            .toLocaleString('tr-TR')}`,
          `lifevault-${getKey(reminder)}`,
          onOpenReminders
        )
      )
    }

    addKeys(NOTIFIED_KEY, keys)
    keys.forEach(key => notifiedRef.current.add(key))
  }, [dueReminders, onOpenReminders])

  function dismiss(items: Reminder[]) {
    const keys = items.map(getKey)
    addKeys(DISMISSED_KEY, keys)
    setDismissed(previous => [...previous, ...keys])
    setError('')
  }

  async function completeReminder(reminder: Reminder) {
    setCompletingId(reminder.id)
    setError('')

    try {
      const response = await fetch(`${API_URL}/${reminder.id}`, {
        method: 'PUT',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${accessToken}`
        },
        body: JSON.stringify({
          title: reminder.title,
          dateTime: reminder.dateTime,
          completed: true
        })
      })

      if (response.status === 401) {
        onUnauthorized()
        return
      }

      // 404: başka yerde silinmiş, listeyi yenilemek yeterli
      if (!response.ok && response.status !== 404) {
        throw new Error('Güncelleme başarısız.')
      }

      setReminders(previous =>
        previous.filter(item => item.id !== reminder.id)
      )
      onChanged()
    } catch {
      setError('Hatırlatıcı güncellenemedi. Tekrar dene.')
    } finally {
      setCompletingId(null)
    }
  }

  if (dueReminders.length === 0) return null

  return (
    <aside
      className="reminder-alerts"
      aria-label="Zamanı gelen hatırlatıcılar"
    >
      <div className="reminder-alerts-header">
        <strong role="status">
          🔔 Zamanı gelen {dueReminders.length} hatırlatıcı
        </strong>

        {dueReminders.length > 1 && (
          <button
            type="button"
            onClick={() => dismiss(dueReminders)}
          >
            Tümünü kapat
          </button>
        )}
      </div>

      {error && (
        <p role="alert" className="reminder-alerts-error">
          {error}
        </p>
      )}

      <ul>
        {dueReminders.map(reminder => (
          <li key={reminder.id}>
            <button
              type="button"
              className="reminder-alert-title"
              onClick={onOpenReminders}
            >
              {reminder.title}
            </button>

            <span>
              {new Date(reminder.dateTime).toLocaleString('tr-TR')}
            </span>

            <div className="reminder-alert-actions">
              <button
                type="button"
                className="primary"
                disabled={completingId !== null}
                onClick={() => completeReminder(reminder)}
              >
                {completingId === reminder.id
                  ? 'Kaydediliyor...'
                  : 'Tamamlandı'}
              </button>

              <button
                type="button"
                onClick={() => dismiss([reminder])}
              >
                Kapat
              </button>
            </div>
          </li>
        ))}
      </ul>
    </aside>
  )
}

export default ReminderNotifier

import { useState } from 'react'

// Tarayıcı bildirimi izni. Tarayıcılar izni yalnızca
// kullanıcı bir düğmeye bastığında sormaya izin verir.
function NotificationPermission() {

  const supported = 'Notification' in window

  const [permission, setPermission] = useState(
    () => supported ? Notification.permission : 'denied'
  )

  async function requestPermission() {
    setPermission(await Notification.requestPermission())
  }

  if (!supported) return null

  return (
    <div className="notification-permission">
      {permission === 'granted' ? (

        <p>
          🔔 Tarayıcı bildirimleri açık. LifeVault bir sekmede
          açıkken zamanı gelen hatırlatıcılar bildirilir.
        </p>

      ) : permission === 'denied' ? (

        <p>
          🔕 Tarayıcı bildirimleri engellenmiş. Açmak için adres
          çubuğunun solundaki simgeye tıklayıp Bildirimler iznini
          ver, sonra sayfayı yenile.
        </p>

      ) : (

        <>
          <p>
            Başka bir sekmedeyken de haberin olsun diye tarayıcı
            bildirimlerini açabilirsin.
          </p>
          <button type="button" onClick={requestPermission}>
            🔔 Bildirimleri aç
          </button>
        </>

      )}
    </div>
  )
}

export default NotificationPermission

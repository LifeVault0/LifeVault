
import {
  useEffect,
  useRef,
  useState,
  type FormEvent,
  type KeyboardEvent
} from 'react'


// Sohbet mesajlarının veri yapısı
interface ChatMessage {
  id: string
  role: 'user' | 'assistant'
  content: string
}

// Backend bağlantısı
interface AIAssistantProps {
  accessToken: string
  onUnauthorized: () => void
}

// AI soru-cevap API'sinden dönen kaynak
interface AISource {
  documentId: number
  documentName: string
  chunkIndex: number
  score: number
}

interface AskResponse {
  answer: string
  sources: AISource[]
}

const MAX_QUESTION_LENGTH = 1000

function AIAssistant(_props: AIAssistantProps) {

  // Sohbet mesajları
  const [messages, setMessages] =
    useState<ChatMessage[]>([])

  // Mesaj yazma alanı
  const [input, setInput] = useState('')

  // API yüklenme durumu
  const [isLoading, setIsLoading] = useState(false)

  // Hata mesajı
  const [error, setError] = useState('')

  // Sohbet alanının referansı
  const messagesContainerRef =
    useRef<HTMLDivElement>(null)

  // OTOMATİK KAYDIRMA
  useEffect(() => {
    const container = messagesContainerRef.current

    if (container) {
      container.scrollTop = container.scrollHeight
    }
  }, [messages, isLoading])

  // AI'YA SORU SORMA - POST API
  async function handleSendMessage(
    event: FormEvent<HTMLFormElement>
  ) {
    event.preventDefault()

    if (isLoading) return

    const messageText = input.trim()

    if (!messageText) return

    if (messageText.length > MAX_QUESTION_LENGTH) {
      setError(
        `Soru en fazla ${MAX_QUESTION_LENGTH} karakter olabilir.`
      )
      return
    }

    setError('')

    // Takip soruları için önceki sohbet
    const history = messages
      .slice(-10)
      .map(message => ({
        role: message.role,
        content: message.content
      }))

    // Kullanıcının mesajını ekle
    setMessages(previous => [
      ...previous,
      {
        id: crypto.randomUUID(),
        role: 'user',
        content: messageText
      }
    ])

    setInput('')
    setIsLoading(true)

    try {
      const response = await fetch(
        'http://localhost:5127/api/ai/ask',
        {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            Authorization: `Bearer ${_props.accessToken}`
          },
          body: JSON.stringify({
            question: messageText,
            history
          })
        }
      )

      // Oturum süresi dolmuşsa
      if (response.status === 401) {
        _props.onUnauthorized()
        return
      }

      if (!response.ok) {
        // Backend'in Türkçe hata mesajını göster
        const problem = await response
          .json()
          .catch(() => null)

        throw new Error(
          problem?.detail ||
          problem?.message ||
          'AI cevap veremedi. Backend bağlantısını kontrol et.'
        )
      }

      const data: AskResponse =
        await response.json()

      // Cevabın altına kullanılan belgeleri ekle
      const sourceNames = [
        ...new Set(
          data.sources.map(source => source.documentName)
        )
      ]

      const answer =
        sourceNames.length === 0
          ? data.answer
          : `${data.answer}\n\n📄 Kaynaklar: ${sourceNames.join(', ')}`

      // Sonucu sohbete ekle
      setMessages(previous => [
        ...previous,
        {
          id: crypto.randomUUID(),
          role: 'assistant',
          content: answer
        }
      ])

    } catch (err) {
      const errorMessage =
        err instanceof Error && err.message !== 'Failed to fetch'
          ? err.message
          : 'AI cevap veremedi. Backend bağlantısını kontrol et.'

      setError(errorMessage)

      setMessages(previous => [
        ...previous,
        {
          id: crypto.randomUUID(),
          role: 'assistant',
          content: `Üzgünüm, şu an cevap veremiyorum. ${errorMessage}`
        }
      ])

    } finally {
      setIsLoading(false)
    }
  }

  // ENTER İLE MESAJ GÖNDERME
  function handleMessageKeyDown(
    event: KeyboardEvent<HTMLTextAreaElement>
  ) {
    if (
      event.key === 'Enter' &&
      !event.shiftKey &&
      !event.nativeEvent.isComposing
    ) {
      event.preventDefault()

      if (isLoading || !input.trim()) return

      event.currentTarget.form?.requestSubmit()
    }
  }

  // SOHBETİ TEMİZLE
  function handleClearChat() {
    if (isLoading) return

    setMessages([])
    setInput('')
    setError('')
  }

  return (
    <section className="documents-page ai-page">

      <h2>✨ LifeVault AI Asistan</h2>

      <p>
        Notların ve belgelerin hakkında sorular
        sorabileceğin dijital asistanın.
      </p>

      {/* AI BİLGİ ALANI */}
      <div className="ai-info">

        <h3>🤖 AI Asistan</h3>

        <p>
          Merhaba! LifeVault AI Asistan
          arayüzüne hoş geldin.
        </p>

        <p>
          Belgelerin hakkında istediğin soruyu
          sorabilirsin. LifeVault, yüklediğin
          belgelerdeki ilgili kısımları bulup
          sana onlara dayanarak cevap verecek.
        </p>

      </div>

      {/* SOHBET ALANI */}
      <div className="ai-chat-box">

        {/* SOHBET BAŞLIĞI */}
        <div className="ai-chat-header">

          <h3>💬 Sohbet</h3>

          <button
            type="button"
            onClick={handleClearChat}
            disabled={isLoading}
          >
            🗑️ Sohbeti Temizle
          </button>

        </div>

        {/* MESAJLAR */}
        <div
          className="ai-messages"
          aria-live="polite"
          ref={messagesContainerRef}
        >

          {messages.length === 0 && !isLoading ? (

            <div className="ai-empty">

              <h3>
                ✨ Nasıl yardımcı olabilirim?
              </h3>

              <p>
                Belgelerinle ilgili sorunu
                aşağıya yaz.
              </p>

              <p>
                Örnek: Kira sözleşmem ne zaman bitiyor?
              </p>

            </div>

          ) : (

            messages.map(message => (

              <div
                key={message.id}
                className={`ai-message ${message.role}`}
              >

                <strong>
                  {message.role === 'user'
                    ? '👤 Sen'
                    : '🤖 AI Asistan'}
                </strong>

                <p
                  style={{
                    whiteSpace: 'pre-wrap'
                  }}
                >
                  {message.content}
                </p>

              </div>

            ))

          )}

          {/* YÜKLENİYOR GÖSTERGESİ */}
          {isLoading && (

            <div
              className="ai-message assistant"
              role="status"
            >

              <strong>
                🤖 AI Asistan
              </strong>

              <p>
                ⏳ Düşünüyorum...
              </p>

            </div>

          )}

        </div>

        {/* HATA MESAJI */}
        {error && (

          <p
            role="alert"
            style={{
              color: '#dc2626',
              marginTop: '12px'
            }}
          >
            ⚠️ {error}
          </p>

        )}

        {/* MESAJ GÖNDERME FORMU */}
        <form
          className="ai-input-form"
          onSubmit={handleSendMessage}
        >

          <label htmlFor="aiMessage">
            Mesajın:
          </label>

          <textarea
            id="aiMessage"
            placeholder="Belgelerinle ilgili bir soru sor..."
            value={input}
            onChange={event =>
              setInput(event.target.value)
            }
            onKeyDown={handleMessageKeyDown}
            rows={3}
            maxLength={MAX_QUESTION_LENGTH}
            disabled={isLoading}
          />

          <button
            type="submit"
            disabled={!input.trim() || isLoading}
          >
            {isLoading
              ? '⏳ Cevap hazırlanıyor...'
              : '✨ Sor'}
          </button>

        </form>

      </div>

    </section>
  )
}

export default AIAssistant

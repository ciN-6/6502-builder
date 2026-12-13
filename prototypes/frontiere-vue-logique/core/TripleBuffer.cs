// PROTOTYPE, jetable. Triple tampon sans verrou : un écrivain, un lecteur, le lecteur voit toujours le plus récent complet.
namespace Proto.Core;

public sealed class TripleBuffer<T> where T : class
{
    const int Fresh = 4;
    readonly T[] _buffers;
    int _back = 0;      // propriété de l'écrivain
    int _middle = 1;    // échangé atomiquement ; bit Fresh = pas encore lu
    int _front = 2;     // propriété du lecteur

    public TripleBuffer(Func<T> create) => _buffers = [create(), create(), create()];

    public T WriteBuffer => _buffers[_back];

    public void Publish() => _back = Interlocked.Exchange(ref _middle, _back | Fresh) & 3;

    public bool TryRead(out T value)
    {
        if ((Volatile.Read(ref _middle) & Fresh) == 0) { value = _buffers[_front]; return false; }
        _front = Interlocked.Exchange(ref _middle, _front) & 3;
        value = _buffers[_front];
        return true;
    }
}

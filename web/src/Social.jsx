import { useCallback, useEffect, useState } from 'react';
import AuthenticatedImage from './AuthenticatedImage.jsx';
import { Identity } from './EditorSidebar.jsx';
import {
    addFriend, getFeed, getFriends, getGallery, getProfile, getSuggestions,
    getUser, removeFriend, searchUsers, setImageLike, updateProfile,
} from './socialApi.js';

function Resource({ load, children, onUnauthorized }) {
    const [result, setResult] = useState(null);
    const [attempt, setAttempt] = useState(0);

    useEffect(() => {
        const controller = new AbortController();
        setResult(null);
        load(controller.signal).then(
            (data) => {
                if (!controller.signal.aborted) setResult({ data });
            },
            (error) => {
                if (controller.signal.aborted) return;
                if (error.status === 401) onUnauthorized();
                else setResult({ error: error.message });
            },
        );
        return () => controller.abort();
    }, [load, attempt, onUnauthorized]);

    if (result?.error) {
        return (
            <div>
                <p className="error" role="alert">{result.error}</p>
                <button className="btn" onClick={() => setAttempt((value) => value + 1)}>Повторить</button>
            </div>
        );
    }

    return result ? children(result.data) : <p role="status">Загрузка…</p>;
}

function PageButtons({ result, onPage }) {
    const last = Math.ceil(result.totalCount / result.pageSize);
    if (last <= 1 && result.page === 1) return null;

    return (
        <nav className="social-actions" aria-label="Страницы">
            <button className="btn" disabled={result.page <= 1} onClick={() => onPage(result.page - 1)}>Назад</button>
            <span>Страница {result.page}</span>
            <button className="btn" disabled={result.page >= last} onClick={() => onPage(result.page + 1)}>Дальше</button>
        </nav>
    );
}

function ImageCard({ image, ownId, openUser, openEditor, onUnauthorized }) {
    const [like, setLike] = useState(image);
    const [pending, setPending] = useState(false);
    const [error, setError] = useState('');
    const { currentVersion, owner } = image;
    const url = image.fileUrl.startsWith('data:')
        ? image.fileUrl
        : `${image.fileUrl}?v=${encodeURIComponent(currentVersion.id)}`;

    async function toggleLike() {
        setPending(true);
        setError('');
        try {
            setLike(await setImageLike(image.id, !like.likedByMe));
        } catch (failure) {
            if (failure.status === 401) onUnauthorized();
            else setError(failure.message);
        } finally {
            setPending(false);
        }
    }

    return (
        <article className="social-card image-card">
            <AuthenticatedImage src={url} alt={owner ? `Изображение автора ${owner.name}` : 'Изображение из галереи'} />
            <div className="image-card-details">
                {owner && <button className="text-button" onClick={() => openUser(owner.id)}>{owner.name}</button>}
                <span>{currentVersion.width} × {currentVersion.height}</span>
                {image.isPrivate && <span>Только мне</span>}
                <button className="btn" aria-pressed={like.likedByMe} disabled={pending} onClick={toggleLike}>
                    {like.likedByMe ? '♥ Убрать лайк' : '♡ Поставить лайк'} · {like.likeCount}
                </button>
                {image.ownerId === ownId && (
                    <button className="btn" onClick={() => openEditor(image.id)}>Редактировать</button>
                )}
                {error && <p className="error" role="alert">{error}</p>}
            </div>
        </article>
    );
}

function Gallery({ userId, ...props }) {
    const [page, setPage] = useState(1);
    const [scope, setScope] = useState('all');
    const load = useCallback(
        (signal) => userId ? getGallery(userId, page, signal) : getFeed(scope, page, signal),
        [userId, scope, page],
    );

    return (
        <>
            {!userId && (
                <div className="social-actions" role="group" aria-label="Работы в ленте">
                    {[['all', 'Все'], ['friends', 'Друзей'], ['me', 'Мои']].map(([value, label]) => (
                        <button key={value} className="btn" aria-pressed={scope === value} onClick={() => {
                            setScope(value);
                            setPage(1);
                        }}>{label}</button>
                    ))}
                </div>
            )}
            <Resource key={`${scope}/${page}`} load={load} onUnauthorized={props.onUnauthorized}>
                {(result) => (
                    <>
                        {result.items.length ? (
                            <div className="social-grid">
                                {result.items.map((image) => <ImageCard key={image.id} image={image} {...props} />)}
                            </div>
                        ) : <p>В этом разделе пока нет работ.</p>}
                        <PageButtons result={result} onPage={setPage} />
                    </>
                )}
            </Resource>
        </>
    );
}

function PeopleList({ people, empty, openUser, changeFriend, pending }) {
    return people.length ? (
        <div className="social-grid">
            {people.map((person) => (
                <article key={person.id} className="social-card person">
                    <button className="text-button" onClick={() => openUser(person.id)}><Identity user={person} /></button>
                    <span>@{person.login}</span>
                    {person.imagesCount != null && <span>Работы: {person.imagesCount}</span>}
                    <button className="btn" disabled={pending} onClick={() => changeFriend(person)}>
                        {person.isFriend ? 'Удалить из друзей' : 'Добавить в друзья'}
                    </button>
                </article>
            ))}
        </div>
    ) : <p>{empty}</p>;
}

function SearchForm({ onSearch, label }) {
    return (
        <form className="social-actions" onSubmit={(event) => {
            event.preventDefault();
            onSearch(new FormData(event.currentTarget).get('query').trim());
        }}>
            <input type="search" name="query" aria-label={label} placeholder="Имя или логин" />
            <button className="btn" type="submit">Найти</button>
        </form>
    );
}

function People({ revision, onUnauthorized, ...props }) {
    const [query, setQuery] = useState('');
    const [page, setPage] = useState(1);
    const load = useCallback((signal) => searchUsers(query, page, signal), [query, page]);

    return (
        <>
            <SearchForm label="Поиск пользователей" onSearch={(value) => { setQuery(value); setPage(1); }} />
            <Resource key={`${query}/${page}/${revision}`} load={load} onUnauthorized={onUnauthorized}>
                {(result) => (
                    <>
                        <PeopleList people={result.items} empty="Пользователи не найдены." {...props} />
                        <PageButtons result={result} onPage={setPage} />
                    </>
                )}
            </Resource>
        </>
    );
}

function Friends({ revision, onUnauthorized, ...props }) {
    const [query, setQuery] = useState('');
    const suggestions = useCallback((signal) => getSuggestions(query, signal), [query]);

    return (
        <>
            <h2>Мои друзья</h2>
            <Resource key={revision} load={getFriends} onUnauthorized={onUnauthorized}>
                {(people) => <PeopleList people={people.map((person) => ({ ...person, isFriend: true }))}
                    empty="У вас пока нет друзей." {...props} />}
            </Resource>
            <h2>Рекомендации</h2>
            <SearchForm label="Поиск рекомендаций" onSearch={setQuery} />
            <Resource key={`${query}/${revision}`} load={suggestions} onUnauthorized={onUnauthorized}>
                {(people) => <PeopleList people={people} empty="Рекомендаций пока нет." {...props} />}
            </Resource>
        </>
    );
}

function ProfileForm({ profile, onSave, onUnauthorized }) {
    const [pending, setPending] = useState(false);
    const [message, setMessage] = useState(null);

    async function submit(event) {
        event.preventDefault();
        const fields = new FormData(event.currentTarget);
        const name = fields.get('name').trim();
        const description = fields.get('description').trim();
        if (name.length < 2) {
            setMessage({ error: true, text: 'Введите имя длиной от 2 символов.' });
            return;
        }
        setPending(true);
        setMessage(null);
        try {
            onSave(await updateProfile({ name, description: description || null }));
            setMessage({ text: 'Профиль сохранён.' });
        } catch (error) {
            if (error.status === 401) onUnauthorized();
            else setMessage({ error: true, text: error.message });
        } finally {
            setPending(false);
        }
    }

    return (
        <form className="social-card profile-form" onSubmit={submit}>
            <strong>@{profile.login}</strong>
            <div>Друзья: {profile.friendsCount} · Работы: {profile.imagesCount} · Получено лайков: {profile.likesReceived}</div>
            <label>Имя<input name="name" required minLength={2} maxLength={100} defaultValue={profile.name} /></label>
            <label>О себе<textarea name="description" maxLength={255} rows={3} defaultValue={profile.description ?? ''} /></label>
            <button className="btn pri" disabled={pending}>Сохранить профиль</button>
            {message && <p className={message.error ? 'error' : undefined} role={message.error ? 'alert' : 'status'}>{message.text}</p>}
        </form>
    );
}

function UserProfile({ id, changeFriend, pending, ...props }) {
    const load = useCallback((signal) => getUser(id, signal), [id]);

    return (
        <Resource load={load} onUnauthorized={props.onUnauthorized}>
            {(user) => (
                <>
                    <div className="social-card person">
                        <Identity user={user} />
                        <span>@{user.login}</span>
                        <span>Друзья: {user.friendsCount} · Работы: {user.imagesCount}</span>
                        {!user.isMe && (
                            <button className="btn" disabled={pending} onClick={() => changeFriend(user)}>
                                {user.isFriend ? 'Удалить из друзей' : 'Добавить в друзья'}
                            </button>
                        )}
                    </div>
                    <h2>Галерея</h2>
                    {user.isMe || user.isFriend ? <Gallery userId={id} {...props} /> : <p>Добавьте пользователя в друзья, чтобы увидеть работы.</p>}
                </>
            )}
        </Resource>
    );
}

const titles = { feed: 'Лента', people: 'Пользователи', friends: 'Друзья', profile: 'Мой профиль', user: 'Профиль пользователя' };

export default function Social({ screen, userId, ownId, openUser, openEditor, onSave, onUnauthorized }) {
    const [revision, setRevision] = useState(0);
    const [pending, setPending] = useState(false);
    const [error, setError] = useState('');

    async function changeFriend(person) {
        setPending(true);
        setError('');
        try {
            await (person.isFriend ? removeFriend(person.id) : addFriend(person.login));
            setRevision((value) => value + 1);
        } catch (failure) {
            if (failure.status === 401) onUnauthorized();
            else setError(failure.message);
        } finally {
            setPending(false);
        }
    }

    const gallery = { ownId, openUser, openEditor, onUnauthorized };
    const people = { openUser, changeFriend, pending, onUnauthorized };

    return (
        <main className="social">
            <h1>{titles[screen]}</h1>
            {error && <p className="error" role="alert">{error}</p>}
            {screen === 'feed' && <Gallery {...gallery} />}
            {screen === 'people' && <People revision={revision} {...people} />}
            {screen === 'friends' && <Friends revision={revision} {...people} />}
            {screen === 'user' && <UserProfile key={revision} id={userId} {...gallery} {...people} />}
            {screen === 'profile' && (
                <>
                    <Resource load={getProfile} onUnauthorized={onUnauthorized}>
                        {(profile) => <ProfileForm profile={profile} onSave={onSave} onUnauthorized={onUnauthorized} />}
                    </Resource>
                    <h2>Мои работы</h2>
                    <Gallery userId={ownId} {...gallery} />
                </>
            )}
        </main>
    );
}


import { useCallback, useEffect, useEffectEvent, useRef, useState } from 'react';
import { EditorSidebar, Identity } from './EditorSidebar.jsx';
import {
    loadEditor,
    loadProject,
    mockMode,
    resetImage,
    restoreVersion,
    saveVersion,
    setProjectLike,
    setProjectVisibility,
    uploadImage,
} from './editorApi.js';
import { defaults, editSteps, imageFilter } from './operations.js';
import AuthScreen from './AuthScreen.jsx';
import { getToken, getAuthUser, clearSession } from './auth.js';
import AuthenticatedImage from './AuthenticatedImage.jsx';
import Social from './Social.jsx';

const autosaveDelayMs = 3000;

const sections = [
    ['editor', 'Редактор'],
    ['feed', 'Лента'],
    ['people', 'Пользователи'],
    ['friends', 'Друзья'],
    ['profile', 'Мой профиль'],
];

function megabytes(bytes) {
    return `${(bytes / 1_000_000).toFixed(1)} МБ`;
}

function currentVersion(project, versionId = project.currentVersionId) {
    return project.versions.find((version) => version.id === versionId);
}

function currentOperations(project) {
    return { ...defaults, ...currentVersion(project)?.operations };
}

function Header({
                    user,
                    usedBytes,
                    quotaBytes,
                    onReturn,
                    busy,
                    onLogout,
                    screen,
                    onNavigate,
                }) {
    function toggleTheme() {
        const { dataset } = document.documentElement;
        const systemDark = window.matchMedia('(prefers-color-scheme: dark)').matches;
        const dark = dataset.theme ? dataset.theme === 'dark' : systemDark;
        dataset.theme = dark ? 'light' : 'dark';
    }

    return (
        <header>
            <div className="logo">
                <i aria-hidden="true" />
                Лаборатория
            </div>

            <div className="sp" />

            <nav className="section-nav" aria-label="Разделы">
                {sections.map(([id, label]) => (
                    <button key={id} className="btn" aria-current={screen === id ? 'page' : undefined}
                        disabled={busy} onClick={() => onNavigate(id)}>{label}</button>
                ))}
            </nav>

            {quotaBytes != null && (
                <div className="store">
                    <div>{user.storage_link}</div>
                    <div>
                        {megabytes(usedBytes)} из {megabytes(quotaBytes)}
                    </div>
                    <progress
                        className="bar"
                        value={usedBytes}
                        max={quotaBytes}
                        aria-label="Заполненность хранилища"
                    />
                </div>
            )}

            <div className="me">
                <Identity user={user} showInitial={false} />
            </div>

            {onReturn && (
                <button
                    className="btn"
                    disabled={busy}
                    onClick={onReturn}
                >
                    Вернуться к своим проектам
                </button>
            )}

            <button
                className="btn"
                onClick={toggleTheme}
                aria-label="Сменить тему"
            >
                Тема
            </button>

            {!mockMode && <button
                className="btn"
                disabled={busy}
                onClick={onLogout}
            >
                Выйти
            </button>}
        </header>
    );
}

function ProjectList({
                         owner,
                         projects,
                         projectId,
                         onSelect,
                         onUpload,
                         busy,
                     }) {
    const title = owner
        ? `Проекты · ${owner.name || owner.login || 'Пользователь'}`
        : 'Мои проекты';

    const fileInput = useRef(null);
    const [privateUpload, setPrivateUpload] = useState(false);

    return (
        <aside aria-label={title}>
            <h3>{title}</h3>

            {onUpload && (
                <div className="upload">
                    <label className="private-upload">
                        <input type="checkbox" checked={privateUpload} disabled={busy}
                            onChange={(event) => setPrivateUpload(event.target.checked)} />
                        Загрузить только для себя
                    </label>
                    <button
                        className="btn"
                        disabled={busy}
                        onClick={() => fileInput.current?.click()}
                        aria-describedby="upload-limit"
                    >
                        Загрузить изображение
                    </button>

                    <small id="upload-limit">
                        JPEG, PNG, WebP · до 10 МиБ
                    </small>

                    <input
                        ref={fileInput}
                        type="file"
                        accept="image/jpeg,image/png,image/webp"
                        hidden
                        onChange={(event) => {
                            const [file] = event.target.files;
                            event.target.value = '';
                            if (file) onUpload(file, privateUpload);
                        }}
                    />
                </div>
            )}

            {projects.length === 0 && <p>Проектов пока нет</p>}

            {projects.map(({ id, image, versions, currentVersionId, likeCount, likedByMe, isPrivate }) => (
                <button
                    key={id}
                    className={id === projectId ? 'proj on' : 'proj'}
                    aria-pressed={id === projectId}
                    disabled={busy}
                    onClick={() => onSelect(id)}
                >
                    <AuthenticatedImage
                        src={image.image_link}
                        alt=""
                    />

                    <span>
            {mockMode ? `Проект #${id}` : `Изображение ${id.slice(0, 8)}`}

                        <small>
              {mockMode ? `${versions.length} верс.` : `v${versions.find(({ id }) => id === currentVersionId)?.number}`} · {megabytes(image.size)}
            </small>

                        {isPrivate && <small>Только мне</small>}

                        {likeCount != null && (
                            <small className={likedByMe ? 'liked' : undefined}>
                <span aria-hidden="true">
                  {likedByMe ? '♥' : '♡'}{' '}
                </span>
                                Лайки: {likeCount}
                            </small>
                        )}
          </span>
                </button>
            ))}
        </aside>
    );
}

function Workspace({
                       project,
                       owner,
                       version,
                       operations,
                       setOperations,
                       onSave,
                       canSave,
                       onReset,
                       onLike,
                       onToggleVisibility,
                       busy,
                   }) {
    if (!project) {
        return (
            <main className="page-status">
                {mockMode
                    ? owner
                        ? 'У друга пока нет проектов'
                        : 'Выберите проект, чтобы открыть редактор'
                    : 'Загрузите изображение, чтобы открыть редактор'}
            </main>
        );
    }

    const { image } = project;
    const { rotate, flipX } = operations;
    const quarterTurn = rotate % 180 !== 0;

    const style = {
        '--image-width': `${image.width}px`,
        '--fit-width': quarterTurn ? '100cqh' : '100cqw',
        '--fit-height': quarterTurn ? '100cqw' : '100cqh',
        '--image-ratio': image.width / image.height,
        filter: imageFilter(operations),
        transform: `rotate(${rotate}deg) scaleX(${flipX ? -1 : 1})`,
    };

    const turn = (degrees) =>
        setOperations((value) => ({
            ...value,
            rotate: value.rotate + degrees,
        }));

    const flip = () =>
        setOperations((value) => ({
            ...value,
            flipX: !value.flipX,
        }));

    return (
        <main>
            <div className="tools">
                {owner ? (
                    <div className="project-owner">
                        <b>Проект #{project.id}</b>
                        <span className="user-description">
              {owner.name || owner.login || 'Пользователь'}
            </span>
                    </div>
                ) : (
                    <>
                        <button
                            className="btn"
                            disabled={busy}
                            onClick={() => turn(-90)}
                        >
                            Повернуть ⟲
                        </button>

                        <button
                            className="btn"
                            disabled={busy}
                            onClick={() => turn(90)}
                        >
                            Повернуть ⟳
                        </button>

                        <button
                            className="btn"
                            disabled={busy}
                            onClick={flip}
                            aria-pressed={flipX}
                        >
                            Отразить
                        </button>

                        <button
                            className="btn"
                            disabled={busy}
                            onClick={onReset}
                        >
                            Сбросить
                        </button>

                        <button className="btn" type="button" disabled={busy}
                            aria-pressed={Boolean(project.isPrivate)} onClick={onToggleVisibility}>
                            Скрыть от друзей
                        </button>
                    </>
                )}

                <span className="sp" />

                {onLike && (
                    <button
                        className="btn like"
                        disabled={busy}
                        onClick={onLike}
                        aria-pressed={project.likedByMe}
                    >
            <span aria-hidden="true">
              {project.likedByMe ? '♥' : '♡'}
            </span>
                        {' '}Лайк{' '}
                        <span>{project.likeCount}</span>
                    </button>
                )}

                {!owner && (
                    <button
                        className="btn pri"
                        disabled={busy || !canSave}
                        onClick={onSave}
                    >
                        Сохранить версию
                    </button>
                )}
            </div>

            <div className="stage">
                <AuthenticatedImage
                    src={image.image_link}
                    alt={
                        owner
                            ? `Изображение проекта #${project.id}`
                            : 'Редактируемое изображение'
                    }
                    style={style}
                />
            </div>

            <div className="meta">
                <span>{image.width}×{image.height}</span>
                <span>{megabytes(image.size)}</span>
                {version && <span>Версия v{version.number}</span>}
            </div>
        </main>
    );
}

function Editor({ initialData, onLogout }) {
    if (!initialData?.user?.id) {
        return (
            <main className="page-status">
                <p>Сервер не вернул данные пользователя.</p>
                <button className="btn" onClick={onLogout}>
                    Вернуться ко входу
                </button>
            </main>
        );
    }

    const firstProject = (initialData.projects || []).find(
        (item) => item.ownerId === initialData.user.id
    );
    const [data, setData] = useState(initialData);
    const [ownProjectId, setOwnProjectId] = useState(firstProject?.id);
    const [operations, setOperations] = useState(() =>
        firstProject ? currentOperations(firstProject) : defaults
    );
    const [friendView, setFriendView] = useState(null);
    const [tab, setTab] = useState('adjustments');
    const [location, setLocation] = useState({ screen: 'editor' });
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState('');
    const [notice, setNotice] = useState(null);
    const projectUpdateInFlight = useRef(false);
    const failedAutosave = useRef(null);

    const owner = friendView?.friend;

    const projects = data.projects.filter(
        (item) => item.ownerId === (owner?.id ?? data.user.id)
    );

    const projectId = friendView
        ? friendView.projectId
        : ownProjectId;

    const project = projects.find((item) => item.id === projectId);

    const version = project &&
        currentVersion(project, friendView?.versionId);
    const savedOperations = mockMode && project ? currentOperations(project) : defaults;
    const canSave = Boolean(project && !owner && (
        mockMode
            ? Object.keys(defaults).some((key) => operations[key] !== savedOperations[key])
            : editSteps(operations).length > 0
    ));
    const autosave = useEffectEvent(() => {
        if (operations !== failedAutosave.current) void saveCurrentVersion(true);
    });

    useEffect(() => {
        if (!canSave || busy) return;
        const timer = window.setTimeout(() => autosave(), autosaveDelayMs);
        return () => window.clearTimeout(timer);
    }, [canSave, busy, operations]);

    useEffect(() => {
        if (!notice) return;

        const timeout = window.setTimeout(() => setNotice(null), 1800);

        return () => window.clearTimeout(timeout);
    }, [notice]);

    async function openProject(id) {
        if (id === projectId || !await saveCurrentVersion()) return;

        if (friendView) {
            setFriendView({
                ...friendView,
                projectId: id,
                versionId: undefined,
            });
        } else if (mockMode) {
            setOwnProjectId(id);
            const selectedProject = projects.find((item) => item.id === id);
            if (selectedProject) {
                setOperations(currentOperations(selectedProject));
            }
        } else if (id !== ownProjectId) {
            return updateProject(() => loadProject(id, data.user.id), (updated) => {
                setOwnProjectId(id);
                setOperations(currentOperations(updated));
            });
        }

        setError('');
    }

    async function openFriend(friend) {
        if (owner?.id === friend.id || !await saveCurrentVersion()) return;

        const firstFriendProject = data.projects.find(
            (item) => item.ownerId === friend.id
        );

        setFriendView({
            friend,
            projectId: firstFriendProject?.id,
            tab: 'friends',
        });

        setError('');
    }

    function returnToOwnProjects() {
        setFriendView(null);
        setError('');
    }

    function reset() {
        if (!mockMode) {
            return updateVersion(
                () => resetImage(project),
                'Открыта версия'
            );
        }

        setOperations(defaults);
        setNotice({ text: 'Правки сброшены' });
    }

    async function updateProject(action, onUpdated) {
        if (projectUpdateInFlight.current) return false;
        projectUpdateInFlight.current = true;
        setBusy(true);
        setError('');

        try {
            const updated = await action();

            setData((previous) => ({
                ...previous,
                projects: previous.projects.some(
                    (item) => item.id === updated.id
                )
                    ? previous.projects.map(
                        (item) => item.id === updated.id ? updated : item
                    )
                    : [...previous.projects, updated],
            }));

            onUpdated?.(updated);
            return true;
        } catch (failure) {
            if (failure.status === 401) onLogout();
            else setError(failure.message);
            return false;
        } finally {
            projectUpdateInFlight.current = false;
            setBusy(false);
        }
    }

    function updateVersion(action, message, showHistory = true) {
        return updateProject(action, (updated) => {
            setOperations(currentOperations(updated));
            if (showHistory) setTab('versions');

            setNotice({
                text: `${message} v${currentVersion(updated).number}`,
            });
        });
    }

    async function saveCurrentVersion(automatic = false) {
        if (!canSave) return true;
        if (projectUpdateInFlight.current) return false;

        const saved = await updateVersion(
            () => saveVersion(project, operations),
            automatic ? 'Автосохранено' : 'Сохранена версия',
            !automatic,
        );

        failedAutosave.current = saved ? null : operations;
        return saved;
    }

    async function upload(file, isPrivate) {
        if (!await saveCurrentVersion()) return;
        return updateVersion(async () => {
            const uploaded = await uploadImage(file, data.user.id, isPrivate);
            setOwnProjectId(uploaded.id);
            return uploaded;
        }, 'Загружено изображение');
    }

    function openEditor(id) {
        setFriendView(null);
        setLocation({ screen: 'editor' });
        if (mockMode) {
            const selected = data.projects.find((item) => item.id === id);
            if (selected) {
                setOwnProjectId(id);
                setOperations(currentOperations(selected));
            }
        } else {
            updateProject(() => loadProject(id, data.user.id), (updated) => {
                setOwnProjectId(id);
                setOperations(currentOperations(updated));
            });
        }
    }

    async function navigate(screen) {
        if (screen === location.screen || !await saveCurrentVersion()) return;

        if (mockMode && screen === 'editor' && location.screen !== 'editor') {
            setBusy(true);
            setError('');
            try {
                const latest = await loadEditor();
                setData(latest);
                setFriendView((view) => latest.friends.some((friend) => friend.id === view?.friend.id) ? view : null);
            } catch (failure) {
                setError(failure.message);
            } finally {
                setBusy(false);
            }
        }
        setLocation({ screen });
    }

    return (
        <div className="app">
            <Header
                user={data.user}
                usedBytes={data.usedBytes}
                quotaBytes={data.quotaBytes}
                onReturn={owner && location.screen === 'editor' ? returnToOwnProjects : undefined}
                busy={busy}
                onLogout={onLogout}
                screen={location.screen}
                onNavigate={navigate}
            />

            {location.screen === 'editor' ? (
                <>
                    <ProjectList
                        owner={owner}
                        projects={projects}
                        projectId={projectId}
                        onSelect={openProject}
                        onUpload={mockMode ? undefined : upload}
                        busy={busy}
                    />

                    <Workspace
                        project={project}
                        owner={owner}
                        version={version}
                        operations={
                            owner
                                ? { ...defaults, ...version?.operations }
                                : operations
                        }
                        setOperations={setOperations}
                        busy={busy}
                        onReset={reset}
                        onToggleVisibility={() => updateProject(
                            () => setProjectVisibility(project, !project.isPrivate),
                            (updated) => setNotice({ text: updated.isPrivate ? 'Проект виден только вам' : 'Проект снова виден друзьям' }),
                        )}
                        onLike={
                            mockMode && project
                                ? () => updateProject(
                                    () => setProjectLike(projectId, !project.likedByMe)
                                )
                                : undefined
                        }
                        canSave={canSave}
                        onSave={() => saveCurrentVersion()}
                    />
                    <EditorSidebar
                        mockMode={mockMode}
                        project={project}
                        activeVersionId={version?.id}
                        friends={data.friends}
                        activeFriendId={owner?.id}
                        onFriendSelect={openFriend}
                        operations={operations}
                        onAdjust={(key, value) =>
                            setOperations((previous) => ({
                                ...previous,
                                [key]: value,
                            }))
                        }
                        onVersionSelect={
                            friendView
                                ? (id) =>
                                    setFriendView({
                                        ...friendView,
                                        versionId: id,
                                    })
                                : (id) =>
                                    updateVersion(
                                        () => restoreVersion(project, id),
                                        'Открыта версия'
                                    )
                        }
                        tab={friendView?.tab ?? tab}
                        onTabChange={
                            friendView
                                ? (id) => setFriendView({ ...friendView, tab: id })
                                : setTab
                        }
                        busy={busy}
                        error={error}
                    />
                </>
            ) : (
                <Social
                    key={location.userId ?? location.screen}
                    screen={location.screen}
                    userId={location.userId}
                    ownId={data.user.id}
                    openUser={(userId) => setLocation({ screen: 'user', userId })}
                    openEditor={openEditor}
                    onSave={(user) => setData((current) => ({ ...current, user: { ...current.user, ...user } }))}
                    onUnauthorized={onLogout}
                />
            )}

            <div
                className={notice ? 'toast show' : 'toast'}
                role="status"
            >
                {notice?.text}
            </div>
        </div>
    );
}

export function App() {
    const [user, setUser] = useState(() =>
        getToken() ? getAuthUser() : null
    );

    const [result, setResult] = useState(null);
    const [attempt, setAttempt] = useState(0);

    useEffect(() => {
        if (!mockMode && (!user || !getToken())) {
            setResult(null);
            return undefined;
        }

        const controller = new AbortController();

        setResult(null);

        loadEditor(controller.signal).then(
            (data) => {
                if (!controller.signal.aborted) {
                    setResult({ data });
                }
            },
            (error) => {
                if (controller.signal.aborted) return;

                if (error.status === 401) {
                    clearSession();
                    setUser(null);
                    setResult(null);
                    return;
                }

                setResult({ error: error.message });
            }
        );

        return () => controller.abort();
    }, [user, attempt]);

    function handleAuthenticated(authenticatedUser) {
        setResult(null);
        setUser(authenticatedUser);
    }

    const handleLogout = useCallback(() => {
        clearSession();
        setResult(null);
        setUser(null);
    }, []);

    if (!mockMode && (!user || !getToken())) {
        return (
            <AuthScreen onAuthenticated={handleAuthenticated} />
        );
    }

    if (result?.data) {
        return (
            <Editor
                initialData={result.data}
                onLogout={handleLogout}
            />
        );
    }

    if (!result) {
        return (
            <main className="page-status" role="status">
                Загрузка редактора…
            </main>
        );
    }

    return (
        <main className="page-status">
            <p role="alert">{result.error}</p>

            <button
                className="btn"
                onClick={() => {
                    setResult(null);
                    setAttempt((value) => value + 1);
                }}
            >
                Повторить
            </button>

            <button className="btn" onClick={handleLogout}>
                Выйти
            </button>
        </main>
    );
}

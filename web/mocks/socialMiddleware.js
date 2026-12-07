function integer(params, name, fallback, max = Number.MAX_SAFE_INTEGER) {
  const value = Number(params.get(name) ?? fallback);
  return Number.isInteger(value) ? Math.min(max, Math.max(1, value)) : fallback;
}

export async function handleSocial(request, response, state, sendJson, readJson) {
  const { pathname, searchParams } = new URL(request.url, 'http://localhost');
  const { method } = request;
  const { user, users, projects, friends } = state;
  const send = (status, body) => {
    sendJson(response, status, body);
    return true;
  };
  const missing = () => send(404, { message: 'Данные недоступны' });
  const isFriend = (id) => friends.some((friend) => friend.id === id);
  const canView = (id) => id === user.id || isFriend(id);
  const isVisible = (project) => project.ownerId === user.id || !project.isPrivate;
  const byOwner = (id) => projects.filter((project) => project.ownerId === id && isVisible(project));
  const person = (item) => ({
    ...item,
    isFriend: isFriend(item.id),
    isMe: item.id === user.id,
    imagesCount: byOwner(item.id).length,
    friendsCount: item.id === user.id ? friends.length : Number(isFriend(item.id)),
  });
  const image = (project) => ({
    id: project.id,
    ownerId: project.ownerId,
    isPrivate: project.isPrivate,
    owner: users.find((owner) => owner.id === project.ownerId),
    fileUrl: project.image.image_link,
    likeCount: project.likeCount,
    likedByMe: project.likedByMe,
    currentVersion: { ...project.image, id: project.currentVersionId },
  });
  const paged = (items) => {
    const page = integer(searchParams, 'page', 1);
    const pageSize = integer(searchParams, 'pageSize', 20, 50);
    const offset = (page - 1) * pageSize;
    return send(200, { page, pageSize, totalCount: items.length, items: items.slice(offset, offset + pageSize) });
  };
  const filteredPeople = () => {
    const query = searchParams.get('query')?.trim().toLowerCase() ?? '';
    return users.filter((item) =>
      item.id !== user.id && (item.login.includes(query) || item.name.toLowerCase().includes(query)));
  };

  if (pathname === '/api/feed' && method === 'GET') {
    const scope = searchParams.get('scope') ?? 'friends';
    const visible = scope === 'all' ? canView : scope === 'me' ? (id) => id === user.id : isFriend;
    return paged(projects.filter((project) => visible(project.ownerId) && isVisible(project)).map(image));
  }

  if (pathname === '/api/profile/me') {
    if (method === 'GET') {
      const likesReceived = byOwner(user.id).reduce((total, project) => total + project.likeCount, 0);
      return send(200, { ...person(user), likesReceived });
    }
    if (method === 'PATCH') {
      const data = await readJson(request);
      const name = data.name?.trim();
      const description = data.description?.trim() || null;
      if (!name || name.length < 2 || name.length > 100 || description?.length > 255) {
        return send(400, { message: 'Имя: 2–100 символов. Описание: до 255 символов.' });
      }
      Object.assign(user, { name, description });
      return send(200, user);
    }
  }

  if (pathname === '/api/users' && method === 'GET') return paged(filteredPeople().map(person));
  const userRoute = /^\/api\/users\/([^/]+)(\/images)?$/.exec(pathname);
  if (userRoute && method === 'GET') {
    const [, id, gallery] = userRoute;
    const item = users.find((candidate) => candidate.id === id);
    if (!item || (gallery && !canView(id))) return missing();
    return gallery ? paged(byOwner(id).map(image)) : send(200, person(item));
  }

  if (pathname === '/api/friends/suggestions' && method === 'GET') {
    const limit = integer(searchParams, 'limit', 10, 50);
    return send(200, filteredPeople().filter((item) => !isFriend(item.id)).slice(0, limit));
  }
  if (pathname === '/api/friends') {
    if (method === 'GET') return send(200, friends.map(person));
    if (method === 'POST') {
      const { login } = await readJson(request);
      const item = users.find((candidate) => candidate.login === login?.trim().toLowerCase());
      if (!item) return missing();
      if (item.id === user.id || isFriend(item.id)) return send(400, { message: 'Дружба уже существует или недоступна' });
      friends.push({ ...item, friendsSince: new Date().toISOString() });
      return send(200, item);
    }
  }
  const friendRoute = /^\/api\/friends\/([^/]+)$/.exec(pathname);
  if (friendRoute && method === 'DELETE') {
    const index = friends.findIndex((friend) => friend.id === friendRoute[1]);
    if (index < 0) return missing();
    friends.splice(index, 1);
    response.writeHead(204).end();
    return true;
  }

  const likeRoute = /^\/api\/social\/images\/([^/]+)\/like$/.exec(pathname);
  if (likeRoute && (method === 'PUT' || method === 'DELETE')) {
    const project = projects.find((item) => String(item.id) === likeRoute[1]);
    if (!project || !canView(project.ownerId) || !isVisible(project)) return missing();
    const likedByMe = method === 'PUT';
    if (project.likedByMe !== likedByMe) {
      project.likedByMe = likedByMe;
      project.likeCount += likedByMe ? 1 : -1;
    }
    return send(200, { imageId: project.id, likedByMe, likeCount: project.likeCount });
  }

  return false;
}

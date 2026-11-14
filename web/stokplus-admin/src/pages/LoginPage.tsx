import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../auth'

const schema = z.object({
  username: z.string().min(1, 'Username is required'),
  password: z.string().min(8, 'Password must be at least 8 characters'),
})

type FormData = z.infer<typeof schema>

export default function LoginPage() {
  const { login } = useAuth()
  const navigate = useNavigate()
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<FormData>({ resolver: zodResolver(schema), defaultValues: { username: '', password: '' } })

  const onSubmit = handleSubmit(async (data) => {
    await login(data.username, data.password)
    navigate('/', { replace: true })
  })

  return (
    <div className="login-page">
      <form className="login-form" onSubmit={onSubmit} noValidate>
        <h1>StokPlus Admin</h1>
        <label>
          Username
          <input {...register('username')} autoComplete="username" />
          {errors.username && <span className="field-error">{errors.username.message}</span>}
        </label>
        <label>
          Password
          <input {...register('password')} type="password" autoComplete="current-password" />
          {errors.password && <span className="field-error">{errors.password.message}</span>}
        </label>
        <button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
    </div>
  )
}
